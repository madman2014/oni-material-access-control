using System;
using System.Collections.Generic;
using System.Threading;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using MaterialGraphResearch;
using Stopwatch=System.Diagnostics.Stopwatch;

namespace MaterialAccessControl {
 internal static class Diagnostic {
  static readonly Stopwatch clock=Stopwatch.StartNew();
  static int mainThread=-1, ruleVersion;
  static long nextSummary,window,queryWindow;
  static int samples,queries,possible,impossible,unknown,skipped,notFiltered;
  static readonly FieldInfo dirtyField=AccessTools.Field(typeof(NavGrid),"DirtyCells");
  static readonly Dictionary<FetchChore,Observation> selected=new Dictionary<FetchChore,Observation>();
  sealed class Observation {
   internal Verdict result;internal int version,source,dest;internal ulong profile;internal long time;
   internal string reason;
  }
  internal static int Version {get{return ruleVersion;}}
  internal static void Invalidate(){Interlocked.Increment(ref ruleVersion);}
  internal static void Reset(bool active){
   mainThread=active?Thread.CurrentThread.ManagedThreadId:-1;
   Invalidate();selected.Clear();MovementTrace.Reset();Enforcement.Reset();PickupProtection.Reset();Preflight.Reset();RetryFeedback.Reset();PickupRouteCheck.Reset();
   window=queryWindow=nextSummary=0;samples=queries=possible=impossible=unknown=skipped=notFiltered=0;
   if(active) Log("SESSION v0.2.2 start mainThread="+mainThread+" typed_search=true movement_trace=true movement_enforced=true task_preflight=true retry_feedback=true");
  }
  internal static bool OnMain {get{return mainThread==Thread.CurrentThread.ManagedThreadId;}}
  static void Log(string msg){Debug.Log("[MAC-DIAG] "+msg);}
  internal static void RuleChanged(int mask,int dir,float min,float max,int[] cells){
   Invalidate();
   if(OnMain&&cells!=null&&cells.Length>0)Log("RULE cell="+cells[0]+" cells="+string.Join(",",Array.ConvertAll(cells,c=>c.ToString()))+" width="+Grid.WidthInCells+" mask="+mask+" dir="+dir+" min="+min+" max="+max+" version="+ruleVersion);
  }
  internal static int[] StandCells(Workable w,int cell){
   if(w==null||!Grid.IsValidCell(cell))return null;
   var offsets=w.GetOffsets(cell);
   if(offsets==null||offsets.Count==0||offsets.Count>128)return null;
   var result=new HashSet<int>();int width=Grid.WidthInCells;
   foreach(var o in offsets){
    int x=cell%width+o.x,y=cell/width+o.y;
    if(x<0||x>=width||y<0||y>=Grid.HeightInCells)continue;
    int c=y*width+x;if(Grid.IsValidCell(c))result.Add(c);
   }
   var arr=new int[result.Count];result.CopyTo(arr);return arr;
  }
  static Cargo Describe(Pickupable item){
   var pe=item.GetComponent<PrimaryElement>();
   bool v=item.GetComponent<Sublimates>()!=null;
   if(pe==null)return new Cargo(true,v,false,0,0);
   v|=Policy.IsVolatileName(pe.ElementID.ToString());
   float t=pe.Temperature-273.15f;
   return new Cargo(true,v,!float.IsNaN(t)&&!float.IsInfinity(t),t,t);
  }
  static bool SampleBudget(){
   long now=clock.ElapsedMilliseconds;
   if(now-window>=1000){window=now;samples=0;}
   if(samples>=32){skipped++;return false;}
   samples++;return true;
  }
  static bool QueryBudget(){
   long now=clock.ElapsedMilliseconds;
   if(now-queryWindow>=1000){queryWindow=now;queries=0;}
   if(queries>=4)return false;
   queries++;return true;
  }
  // Scan only reachable local links on the simulation thread. No full graph build,
  // no navigation-update hooks, no saved path or Unity API access on worker threads.
  internal static Verdict Search(Navigator nav,GateGeometry geometry,ulong profile,int[] sources,int[] dest,
    out int visited,out int edges,out int pending,out long ms,out string reason,out int blocked,out int boundary,out int filteredVisited) {
   visited=edges=pending=blocked=boundary=filteredVisited=0;ms=0;reason="live";
   var timer=Stopwatch.StartNew();
   // Never splice links from different duplicant grids. Preserve NavType.
   var grids=new List<NavGrid>();
   if(nav==null||nav.NavGrid==null){reason="missing_grid";return Verdict.Unknown;}
   grids.Add(nav.NavGrid);
   int cells=Grid.CellCount;
   if(grids.Count==0||cells<=0||dirtyField==null){reason="missing_grid";return Verdict.Unknown;}
   foreach(var grid in grids){
    var dirty=dirtyField.GetValue(grid) as List<int>;
    if(dirty==null){reason="missing_dirty";return Verdict.Unknown;}
    pending+=dirty.Count;
    if(grid.Links==null||grid.transitions==null||grid.maxLinksPerCell<=0||
      (long)grid.maxLinksPerCell*cells>grid.Links.Length){reason="incomplete_grid";return Verdict.Unknown;}
   }
   var identity=nav.GetComponent<MinionIdentity>(); if(identity==null||identity.assignableProxy==null){reason="missing_identity";return Verdict.Unknown;}
   var proxy=identity.assignableProxy.Get(); if(proxy==null||GridRestrictionSerializer.Instance==null){reason="missing_proxy";return Verdict.Unknown;}
   var prefab=proxy.GetComponent<KPrefabID>();if(prefab==null){reason="missing_prefab";return Verdict.Unknown;}
   int proxyID=prefab.InstanceID, defaultKey=GridRestrictionSerializer.Instance.GetTagId(proxy.GetMinionModel());
   var resume=nav.GetComponent<MinionResume>(); bool canSwim=resume==null||resume.HasPerk(Db.Get().SkillPerks.CanSwim);
   int scanned=0;bool incomplete=false;
   const int stride=16;
   GuidedSearch.Expand expansion=(state,filtered,output,rejected)=>{
    int source=state/stride,navType=state%stride;
    if(source<0||source>=cells){incomplete=true;return false;}
    foreach(var grid in grids){
     var links=grid.Links;var transitions=grid.transitions;
     int start=source*grid.maxLinksPerCell;
     for(int k=0;k<grid.maxLinksPerCell;k++){
      if(++scanned>100000||((scanned&127)==0&&timer.ElapsedMilliseconds>=8))return false;
      var link=links[start+k];int to=link.link;
      if(to==PathFinder.InvalidHandle)break;
      if(to<0||to>=cells){incomplete=true;return false;}
      if((int)link.startNavType!=navType)continue;
      int endType=(int)link.endNavType;if(endType<0||endType>=stride){incomplete=true;return false;}
      if(!canSwim&&(navType==(int)NavType.Swim||endType==(int)NavType.Swim))continue;
      int toState=to*stride+endType;
      if(link.transitionId>=transitions.Length){incomplete=true;return false;}
      if(!Grid.HasPermission(to,proxyID,defaultKey,source,(NavType)navType))continue;
      bool permitted=true;var nativeOffsets=transitions[link.transitionId].voidOffsets;
      if(nativeOffsets!=null)foreach(var o in nativeOffsets){int c=Grid.OffsetCell(source,o);if(!Grid.HasPermission(c,proxyID,defaultKey,source,(NavType)navType)){permitted=false;break;}}
      if(!permitted)continue;
      if(filtered){
       ulong bits=geometry.Segment(source,to);
       if(link.transitionId<transitions.Length){
        var offsets=transitions[link.transitionId].voidOffsets;
        if(offsets!=null)foreach(var o in offsets)bits|=geometry.Offset(source,to,o.x,o.y);
       }else {incomplete=true;return false;}
       if((bits&profile)!=0){rejected.Add(toState);continue;}
      }
      output.Add(toState);
     }
    }
    return true;
   };
   int width=Grid.WidthInCells;
   Func<int,int> priority=c=>{
    c/=stride;int x=c%width,y=c/width,best=int.MaxValue;
    foreach(int t in dest){int d=Math.Abs(x-t%width)+Math.Abs(y-t/width);if(d<best)best=d;}
    return best;
   };
   int initialPending=pending;
   Func<bool> clean=()=>{
    if(initialPending!=0)return false;
    foreach(var grid in grids){var dirty=dirtyField.GetValue(grid) as List<int>;if(dirty==null||dirty.Count!=0)return false;}
    return true;
   };
      var starts=new List<int>();var ends=new List<int>();
   var types=nav.NavGrid.ValidNavTypes;
   if(types==null||types.Length==0||cells>int.MaxValue/stride){reason="missing_navtypes";return Verdict.Unknown;}
   foreach(var t in types){
    int k=(int)t;if(k<0||k>=stride){reason="unsupported_navtype";return Verdict.Unknown;}
    foreach(int c in sources)starts.Add(c*stride+k);
    foreach(int c in dest)ends.Add(c*stride+k);
   }
   var result=GuidedSearch.Compare(starts.ToArray(),ends.ToArray(),20000,priority,expansion,()=>timer.ElapsedMilliseconds>=8,clean);
   visited=result.Visited;filteredVisited=result.FilteredVisited;blocked=result.Blocked;boundary=result.Boundary;
   edges=scanned;ms=timer.ElapsedMilliseconds;reason=result.Reason;
   if(reason=="search_incomplete"||reason=="baseline_incomplete")reason=incomplete?"incomplete_link":(reason=="search_incomplete"?"search_budget":"baseline_budget");
   if(result.Verdict==Verdict.Impossible&&!clean()){reason="dirty_after";return Verdict.Unknown;}
   if(result.Verdict==Verdict.Possible&&pending>0)reason+="_dirty";
   return result.Verdict;
  }
  internal static void Inspect(Chore.Precondition.Context context){
   if(!OnMain||!Runtime.Active)return;
   try{
    if(context.consumerState==null||context.consumerState.navigator==null||
      !Runtime.ByNavigator.ContainsKey(context.consumerState.navigator))return;
    var chore=context.chore as FetchChore;var item=context.data as Pickupable;
    if(chore==null||item==null||chore.destination==null)return;
    if(!SampleBudget())return;
    int a=item.cachedCell,b=chore.destination.GetCell();
    Cargo cargo=Describe(item);
    ulong profile=0;Verdict result=Verdict.Unknown;
    string reason="no_rules";int visited=0,edges=0,pending=0,blocked=0,boundary=0,filteredVisited=0;long ms=0;
    var rules=new List<Rule>(new HashSet<Rule>(Runtime.Rules.Values)); rules.Sort((r1,r2)=>r1.cells[0].CompareTo(r2.cells[0]));
    var pe=item.GetComponent<PrimaryElement>();
    string element=pe==null?"unknown":pe.ElementID.ToString();
    // Native Pickupable.OnPrefabInit assigns targetWorkable=this.
    // Only a distinct proxy needs special handling.
    if(item.targetWorkable!=null&&!ReferenceEquals(item.targetWorkable,item))reason="external_workable";
    else if(rules.Count>64)reason="gate_limit";
    else if(rules.Count>0){
     var geometry=new GateGeometry(Grid.WidthInCells,Grid.CellCount,rules);
     profile=geometry.Profile(cargo);
     if(profile==0){reason="not_filtered";notFiltered++;}
     else if(!QueryBudget())reason="rate_budget";
     else {
      int[] source=StandCells(item,a),dest=StandCells(chore.destination,b);
      reason="endpoints";
      if(source!=null&&dest!=null&&source.Length>0&&dest.Length>0)
       result=Search(context.consumerState.navigator,geometry,profile,source,dest,out visited,out edges,out pending,out ms,out reason,out blocked,out boundary,out filteredVisited);
     }
    }
    if(result==Verdict.Possible)possible++;else if(result==Verdict.Impossible)impossible++;else if(reason!="not_filtered")unknown++;
    int key=RuntimeHelpers.GetHashCode(chore);
    if(selected.Count>=512)selected.Clear();
    selected[chore]=new Observation{result=result,version=ruleVersion,source=a,dest=b,profile=profile,time=clock.ElapsedMilliseconds,reason=reason};
    Log("DISPATCH chore="+key+" item="+item.GetInstanceID()+" element="+element+" source="+a+" dest="+b+
      " volatile="+cargo.volatileCargo+" temp="+(cargo.hasTemperature?cargo.low.ToString("F1",System.Globalization.CultureInfo.InvariantCulture):"unknown")+
      " profile="+profile.ToString("X")+" prediction="+result+" version="+ruleVersion+" reason="+reason+
      " gates="+rules.Count+" visited="+visited+" edges="+edges+" pending="+pending+" ms="+ms+" blocked_edges="+blocked+" boundary="+boundary+" filtered_visited="+filteredVisited+" width="+Grid.WidthInCells+" nav="+context.consumerState.navigator.GetInstanceID());
    Summary();
   }catch(Exception e){unknown++;if(unknown<=5||unknown%100==0)Log("INSPECT unavailable "+e.GetType().Name+" "+e.Message);}
  }
  static void Summary(){
   long now=clock.ElapsedMilliseconds;if(now<nextSummary)return;
   nextSummary=now+10000;
   Log("SUMMARY possible="+possible+" impossible="+impossible+" unknown="+unknown+" not_filtered="+notFiltered+" budget_skips="+skipped+Enforcement.Stats()+PickupProtection.Stats()+Preflight.Stats()+PickupRouteCheck.Stats());
  }
  internal static void Complete(FetchChore chore,Pickupable item,bool success){
   if(!OnMain)return;
   try{
    Observation o;if(!selected.TryGetValue(chore,out o))return;
    selected.Remove(chore);
    Log("END chore="+RuntimeHelpers.GetHashCode(chore)+" success="+success+" dispatch_prediction="+o.result+
      " dispatch_version="+o.version+" current_version="+ruleVersion+" source="+o.source+" dest="+o.dest+" profile="+o.profile.ToString("X")+
      " reason="+o.reason+" elapsed_ms="+(clock.ElapsedMilliseconds-o.time)+" delivered_item="+(item==null?0:item.GetInstanceID()));
   }catch(Exception e){Log("END unavailable "+e.GetType().Name);}
  }
 }
 [HarmonyPatch(typeof(Game),"OnSpawn")]
 internal static class DiagnosticStart {static void Prefix(){Diagnostic.Reset(true);}}
 [HarmonyPatch(typeof(Game),"OnCleanUp")]
 internal static class DiagnosticStop {static void Prefix(){Diagnostic.Reset(false);}}
 [HarmonyPatch(typeof(ChoreDriver),"SetChore")]
 internal static class DiagnosticDispatch {static void Prefix(ChoreDriver __instance,Chore.Precondition.Context __0){if(__0.chore!=null && __instance.GetCurrentChore()!=__0.chore)Diagnostic.Inspect(__0);}}
 [HarmonyPatch(typeof(FetchChore),"FetchAreaEnd")]
 internal static class DiagnosticEnd {static void Prefix(FetchChore __instance,Pickupable __1,bool __2){Diagnostic.Complete(__instance,__1,__2);}}
}
