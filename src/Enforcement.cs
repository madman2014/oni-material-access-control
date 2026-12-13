using System;
using System.Threading;
using HarmonyLib;
using UnityEngine;

namespace MaterialAccessControl {
 internal static class Enforcement {
  static long searchDenials,actualDenials,errors;
  static readonly Cargo allViolating=new Cargo(true,true,true,float.NegativeInfinity,float.PositiveInfinity);
  internal static void Reset(){Interlocked.Exchange(ref searchDenials,0);Interlocked.Exchange(ref actualDenials,0);Interlocked.Exchange(ref errors,0);}
  internal static string Stats(){return " search_denials="+Interlocked.Read(ref searchDenials)+" actual_denials="+Interlocked.Read(ref actualDenials)+" enforcement_errors="+Interlocked.Read(ref errors);}
  internal static bool Deny(Cargo cargo,int source,int dest,CellOffset[] offsets,int width) {
   if(cargo==null||!cargo.carrying||width<=0||source<0||dest<0)return false;
   int sx=source%width,sy=source/width,dx=dest%width-sx,dy=dest/width-sy;
   int span=Math.Max(Math.Abs(dx),Math.Abs(dy));if(span==0||span>8)return false;
   if(RoutePolicy.DenySegment(Runtime.Rules,cargo,source,dest,width))return true;
   if(offsets!=null)foreach(var o in offsets){
    int x=sx+o.x,y=sy+o.y;if(x<0||x>=width||y<0)continue;
    if(RoutePolicy.DenyAt(Runtime.Rules,cargo,source,y*width+x,dx,dy,width))return true;
   }
   return false;
  }
  internal static void FilterSearch(ref PathFinder.PotentialPath path,int from,int proxy,ref bool allowed){
   // Worker threads read published immutable cargo and door rules only.
   if(!allowed||!Runtime.Active||PickupRouteCheck.InProbe)return;
   Cargo cargo;if(!Runtime.Loads.TryGetValue(proxy,out cargo))return;
   if(RoutePolicy.DenySegment(Runtime.Rules,cargo,from,path.cell,Grid.WidthInCells)){
    allowed=false;Interlocked.Increment(ref searchDenials);RetryFeedback.Note(proxy);
   }
  }
  internal static bool BeforeMove(Navigator nav,NavGrid.Transition tr){
   if(!Runtime.Active||!Diagnostic.OnMain)return true;
   CargoTracker tracker;if(!Runtime.ByNavigator.TryGetValue(nav,out tracker)||tracker==null)return true;
   int a=Grid.PosToCell(nav),w=Grid.WidthInCells;if(!Grid.IsValidCell(a)||w<=0)return true;
   int x=a%w+tr.x,y=a/w+tr.y;if(x<0||x>=w||y<0||y>=Grid.HeightInCells)return true;
   int b=y*w+x;if(!Grid.IsValidCell(b))return true;
   // Fresh cargo only when geometric policy could reject a transition.
   // Use an all-violating probe, including all finite temperature limits.
   var probe=allViolating;
   if(!Deny(probe,a,b,tr.voidOffsets,w))return true;
   Cargo cargo=tracker.ReadCargo();
   if(!Deny(cargo,a,b,tr.voidOffsets,w))return true;
   RetryFeedback.Note(nav);long n=Interlocked.Increment(ref actualDenials);
   if(n<=20||n%20==0)UnityEngine.Debug.Log("[MAC-ENFORCE] BLOCK nav="+nav.GetInstanceID()+" from="+a+" to="+b+" volatile="+cargo.volatileCargo+" low="+cargo.low+" high="+cargo.high+" count="+n+" version="+Diagnostic.Version);
   // Native AdvancePath uses Stop(false,true) on failed routes. Do not move,
   // drop items, mark success or forge a path; let the native chore recover.
   try{if(!nav.Stop(false,true))nav.Trigger((int)GameHashes.NavigationFailed,null);}catch(Exception e){Error(e);}
   return false;
  }
  internal static void Error(Exception e){long n=Interlocked.Increment(ref errors);if(n<=5||n%100==0)UnityEngine.Debug.LogWarning("[MAC-ENFORCE] unavailable "+e);}
 }
 [HarmonyPatch(typeof(MinionPathFinderAbilities),"TraversePath")]
 internal static class SearchEnforcement {
  static void Postfix(ref PathFinder.PotentialPath __0,int __1,int ___proxyID,ref bool __result){
   try{Enforcement.FilterSearch(ref __0,__1,___proxyID,ref __result);}catch(Exception e){Enforcement.Error(e);}
  }
 }
 [HarmonyPatch(typeof(Navigator),"BeginTransition")]
 internal static class MovementEnforcement {
  static bool Prefix(Navigator __instance,NavGrid.Transition __0){
   try{return Enforcement.BeforeMove(__instance,__0);}catch(Exception e){Enforcement.Error(e);return true;}
  }
 }
 [HarmonyPatch(typeof(Navigator),"AdvancePath")]
 internal static class RefreshBeforePath {
  static void Prefix(Navigator __instance){
   if(!Runtime.Active||!Diagnostic.OnMain)return;
   CargoTracker tracker;if(Runtime.ByNavigator.TryGetValue(__instance,out tracker)&&tracker!=null)tracker.RefreshCargo();
  }
 }
}
