using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using HarmonyLib;
using MaterialGraphResearch;

namespace MaterialAccessControl {
 // Isolated, bounded search at the actual pickup stand. Carry native suit
 // flags across links; use a private abilities instance and no shared PathGrid.
 internal static class PickupRouteCheck {
  [ThreadStatic] internal static bool InProbe;
  static readonly Stopwatch clock=Stopwatch.StartNew();
  static readonly FieldInfo dirtyField=AccessTools.Field(typeof(NavGrid),"DirtyCells");
  static long window,spent;
  static int windowQueries;
  static long checks,queries,blocked,possible,unknown,budget,cooldown;
  const int StateStride=PickupState.Stride;
  internal static void Reset(){window=spent=0;windowQueries=0;checks=queries=blocked=possible=unknown=budget=cooldown=0;InProbe=false;}
  internal static string Stats(){return " pickup_route_checks="+checks+" pickup_route_queries="+queries+" pickup_route_blocked="+blocked+" pickup_route_possible="+possible+" pickup_route_unknown="+unknown+" pickup_route_budget="+budget+" pickup_route_cooldown="+cooldown;}
  internal static bool Deny(Navigator nav,Pickupable item,Cargo cargo){
   if(!Runtime.Active||!Diagnostic.OnMain||InProbe||item==null||cargo==null)return false;
   FetchChore chore;RouteKey key;
   if(!RetryFeedback.TryPickup(nav,item,out chore,out key))return false;
   checks++;
   if(RetryFeedback.Blocked(key)){cooldown++;return true;}
   long now=clock.ElapsedMilliseconds;
   if(now-window>=1000){window=now;windowQueries=0;spent=0;}
   if(windowQueries>=4||spent>=16){budget++;return false;}
   windowQueries++;queries++;long start=clock.ElapsedTicks;
   int visited=0,edges=0;string reason="unknown";
   try{
    var r=Check(nav,chore,cargo,null,out visited,out edges,out reason);
    if(r==Verdict.Impossible){
     RetryFeedback.Note(nav);
     long n=++blocked;
     if(n<=30||n%100==0)UnityEngine.Debug.Log("[MAC-PICKUP-ROUTE] BLOCK source="+key.Source+" dest="+key.Destination+" nav="+nav.GetInstanceID()+" reason="+reason+" visited="+visited+" edges="+edges+" version="+key.Version);
     return true;
    }
    if(r==Verdict.Possible)possible++;else unknown++;
    return false;
   }finally{spent+=Math.Max(1,(clock.ElapsedTicks-start)*1000/Stopwatch.Frequency);}
  }
  internal static Verdict Check(Navigator nav,FetchChore chore,Cargo cargo,int[] pickup,out int visited,out int edges,out string reason){
   visited=edges=0;reason="missing_state";
   if(nav==null||chore==null||chore.destination==null||dirtyField==null)return Verdict.Unknown;
   int cells=Grid.CellCount,w=Grid.WidthInCells,src=Grid.PosToCell(nav),dest=chore.destination.GetCell();
   var grid=nav.NavGrid;
   if(grid==null||w<=0||cells<=0||cells>int.MaxValue/(2*StateStride)||!Grid.IsValidCell(src)||!Grid.IsValidCell(dest))return Verdict.Unknown;
   int mode=(int)nav.CurrentNavType,flags=(int)nav.flags;
   if(mode<0||mode>=16||flags<0||flags>=32||grid.ValidNavTypes==null||grid.Links==null||grid.transitions==null||grid.maxLinksPerCell<=0||(long)grid.maxLinksPerCell*cells>grid.Links.Length)return Verdict.Unknown;
   var raw=Diagnostic.StandCells(chore.destination,dest);
   var legal=PreflightPolicy.LegalStands(Runtime.Rules,raw,dest,cargo,false,w);
   if(legal==null){reason="missing_stands";return Verdict.Unknown;}
   if(legal.Length==0){reason="no_legal_delivery_stand";return Verdict.Impossible;}
   var dirty=dirtyField.GetValue(grid) as List<int>;
   if(dirty==null)return Verdict.Unknown;
   int initialDirty=dirty.Count;
   int phaseSize=cells*StateStride; bool twoStage=pickup!=null;
   if(twoStage&&pickup.Length==0){reason="no_legal_pickup_stand";return Verdict.Impossible;}
   var pickupSet=twoStage?new HashSet<int>(pickup):null;
   var targets=new List<int>();
   foreach(int c in legal)foreach(var t in grid.ValidNavTypes){
    int k=(int)t;if(k<0||k>=16)return Verdict.Unknown;
    for(int f=0;f<32;f++)targets.Add(JourneyState.Encode(PickupState.Encode(c,k,f),true,phaseSize));
   }
   if(targets.Count==0)return Verdict.Unknown;
   // The native constructor does not refresh identity and skills.
   var abilities=new MinionPathFinderAbilities(nav);abilities.Refresh();
   var timer=Stopwatch.StartNew();int scanned=0;bool incomplete=false;
   Func<bool> clean=()=>initialDirty==0&&dirty.Count==0;
   Func<int,int> priority=state=>{
    bool carrying=JourneyState.Carrying(state,phaseSize);
    int c=PickupState.Cell(JourneyState.Navigation(state,phaseSize)),x=c%w,y=c/w,best=int.MaxValue;
    foreach(int t in carrying?legal:pickup){int d=Math.Abs(x-t%w)+Math.Abs(y-t/w);if(d<best)best=d;}return best+(carrying?0:1000000);
   };
   GuidedSearch.Expand expand=(state,filtered,allowed,rejected)=>{
    bool carrying=JourneyState.Carrying(state,phaseSize);int native=JourneyState.Navigation(state,phaseSize);
    int from=PickupState.Cell(native),nt=PickupState.Mode(native),f=PickupState.Equipment(native);
    if(!carrying&&pickupSet.Contains(from))allowed.Add(JourneyState.Encode(native,true,phaseSize));
    int first=from*grid.maxLinksPerCell;
    for(int i=0;i<grid.maxLinksPerCell;i++){
     if(++scanned>100000||((scanned&127)==0&&timer.ElapsedMilliseconds>=8))return false;
     var link=grid.Links[first+i];int to=link.link;if(to==PathFinder.InvalidHandle)break;
     if((int)link.startNavType!=nt)continue;
     if(to<0||to>=cells||(int)link.endNavType<0||(int)link.endNavType>=16||link.transitionId>=grid.transitions.Length){incomplete=true;return false;}
     var next=new PathFinder.PotentialPath(to,link.endNavType,(PathFinder.PotentialPath.Flags)f);
     // Native permission, tube entry, skill and suit transitions. Our own
     // TraversePath postfix skips only this isolated speculative call.
     if(!abilities.TraversePath(ref next,from,(NavType)nt,link.cost,link.transitionId,PathFinder.IsSubmerged(to)))continue;
     int nf=(int)next.flags;if(nf<0||nf>=32){incomplete=true;return false;}
     int state2=JourneyState.Encode(PickupState.Encode(to,(int)link.endNavType,nf),carrying,phaseSize);
     if(filtered&&carrying&&Enforcement.Deny(cargo,from,to,grid.transitions[link.transitionId].voidOffsets,w))rejected.Add(state2);
     else allowed.Add(state2);
    }
    return true;
   };
   GuidedSearch.Result r;
   InProbe=true;
   try{r=GuidedSearch.Compare(new[]{JourneyState.Encode(PickupState.Encode(src,mode,flags),!twoStage,phaseSize)},targets.ToArray(),20000,priority,expand,()=>timer.ElapsedMilliseconds>=8,clean);}
   finally{InProbe=false;}
   visited=r.Visited;edges=scanned;reason=incomplete?"incomplete":r.Reason;
   if(r.Verdict==Verdict.Impossible&&!clean()){reason="dirty_after";return Verdict.Unknown;}
   return r.Verdict;
  }
 }
}
