using System;
using System.Collections.Generic;
using System.Diagnostics;
using HarmonyLib;
using MaterialGraphResearch;
using UnityEngine;


namespace MaterialAccessControl {
 // Observe original transition starts, without changing path or movement.
 internal static class MovementTrace {
  static int version=int.MinValue;
  static GateGeometry geometry;
  static List<Rule> activeRules;
  static readonly Stopwatch clock=Stopwatch.StartNew();
  static long window;
  static int emitted,sequence;
  internal static void Reset(){geometry=null;activeRules=null;version=int.MinValue;window=0;emitted=0;sequence=0;}
  internal static bool Enabled {get{return Runtime.Active&&Diagnostic.OnMain;}}
  internal static bool PermitLog(){
   long now=clock.ElapsedMilliseconds;
   if(now-window>=1000){window=now;emitted=0;}
   return emitted++<24;
  }
  internal static void Inspect(Navigator nav,NavGrid.Transition transition){
   if(!Enabled)return;
   try{
    CargoTracker tracker;if(!Runtime.ByNavigator.TryGetValue(nav,out tracker)||tracker==null)return;
    if(version!=Diagnostic.Version){
     geometry=null;
     var rules=new List<Rule>(new HashSet<Rule>(Runtime.Rules.Values)); rules.Sort((r1,r2)=>r1.cells[0].CompareTo(r2.cells[0])); activeRules=rules;
     if(rules.Count>0&&rules.Count<=64)geometry=new GateGeometry(Grid.WidthInCells,Grid.CellCount,rules);
     version=Diagnostic.Version;
    }
    if(geometry==null)return;
    int a=Grid.PosToCell(nav);
    tracker.ObservePosition(a,true);
    if(!Grid.IsValidCell(a))return;
    int dx=transition.x,dy=transition.y;
    if(Math.Max(Math.Abs(dx),Math.Abs(dy))>8||(dx==0&&dy==0))return;
    int x=a%Grid.WidthInCells+dx,y=a/Grid.WidthInCells+dy;
    if(x<0||x>=Grid.WidthInCells||y<0||y>=Grid.HeightInCells)return;
    int b=y*Grid.WidthInCells+x;
    if(!Grid.IsValidCell(b))return;
    ulong gates=geometry.Segment(a,b);
    if(transition.voidOffsets!=null)foreach(var o in transition.voidOffsets)gates|=geometry.Offset(a,b,o.x,o.y);
        // Separate proximity witness: log nearby movement even when gate policy
    // says no crossing. This lets us see false negatives of the geometry.
    ulong near=0;
    int w=Grid.WidthInCells,ax=a%w,ay=a/w,bx=b%w,by=b/w;
    for(int i=0;i<activeRules.Count;i++)foreach(int cell in activeRules[i].cells){
     int gx=cell%w,gy=cell/w;
     if(gx>=Math.Min(ax,bx)-2&&gx<=Math.Max(ax,bx)+2&&gy>=Math.Min(ay,by)-2&&gy<=Math.Max(ay,by)+2){near|=1UL<<i;break;}
    }
    if((gates|near)==0)return;
    Cargo c=tracker.ReadCargo();
    if(c==null||!c.carrying||!PermitLog())return;
    ulong profile=geometry.Profile(c);
    int id=++sequence;
    UnityEngine.Debug.Log("[MAC-DIAG] MOVE_BEGIN seq="+id+" nav="+nav.GetInstanceID()+" from="+a+" to="+b+
      " start="+transition.start+" end="+transition.end+" transition="+transition.id+
      " cargo="+c.carrying+" volatile="+c.volatileCargo+" low="+(c.hasTemperature?c.low.ToString("F1",System.Globalization.CultureInfo.InvariantCulture):"unknown")+
      " high="+(c.hasTemperature?c.high.ToString("F1",System.Globalization.CultureInfo.InvariantCulture):"unknown")+
      " profile="+profile.ToString("X")+" gate_bits="+gates.ToString("X")+" near_bits="+near.ToString("X")+" would_block="+((gates&profile)!=0)+" version="+version);
    tracker.RecordMove(id,a,b,version);
   }catch(Exception e){if(PermitLog())UnityEngine.Debug.Log("[MAC-DIAG] MOVE unavailable "+e.GetType().Name+" "+e.Message);}
  }
 }
 [HarmonyPatch(typeof(TransitionDriver),"BeginTransition",new Type[]{typeof(Navigator),typeof(NavGrid.Transition),typeof(float)})]
 internal static class TransitionObservation {
  static void Prefix(Navigator __0,NavGrid.Transition __1){if(MovementTrace.Enabled)MovementTrace.Inspect(__0,__1);}
 }
}
