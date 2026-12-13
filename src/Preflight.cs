using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using HarmonyLib;
using MaterialGraphResearch;

namespace MaterialAccessControl {
 internal static class Preflight {
  internal sealed class Scope {
   internal Scope prior;internal Navigator nav;internal FetchChore chore;internal int version;
   internal readonly Dictionary<Pickupable,bool> checkedItems=new Dictionary<Pickupable,bool>();
  }
  sealed class Pending {
   internal Navigator nav;internal FetchChore chore;internal Pickupable item;
   internal RouteKey route;internal CandidateKey id;internal long requested;
  }
  [ThreadStatic] internal static Scope current;
  static readonly Stopwatch clock=Stopwatch.StartNew();
  static readonly CandidateCache cache=new CandidateCache(4096);
  static readonly Queue<Pending> queue=new Queue<Pending>();
  static readonly Dictionary<CandidateKey,Pending> queued=new Dictionary<CandidateKey,Pending>();
  static long window,spent,nextReport;
  static int windowQueries,queries,checks,denied,passed,unknown,budget,errors,alternativeChecks;
  static long cacheHits,journeyQueries,journeyUnknown,verificationDeferred,queuedCount,pumped,stale,overflow,verifiedPass,unclassified;
  static int geometryVersion=int.MinValue;
  static GateGeometry geometry;
  internal static void Reset(){
   current=null;window=clock.ElapsedMilliseconds;spent=nextReport=0;windowQueries=queries=checks=denied=passed=unknown=budget=errors=alternativeChecks=0;
   geometryVersion=int.MinValue;geometry=null;cache.Clear();queue.Clear();queued.Clear();
   cacheHits=journeyQueries=journeyUnknown=verificationDeferred=queuedCount=pumped=stale=overflow=verifiedPass=unclassified=0;
  }
  static bool Ready(){
   if(!Runtime.Active||!Diagnostic.OnMain)return false;
   if(geometryVersion!=Diagnostic.Version){
    geometryVersion=Diagnostic.Version;geometry=null;cache.Clear();queue.Clear();queued.Clear();
    var rules=new List<Rule>(new HashSet<Rule>(Runtime.Rules.Values));rules.Sort((a,b)=>a.cells[0].CompareTo(b.cells[0]));
    if(rules.Count>0&&rules.Count<=64)geometry=new GateGeometry(Grid.WidthInCells,Grid.CellCount,rules);
   }
   return geometry!=null;
  }
  internal static Scope Enter(Chore.Precondition.Context c){
   if(!Runtime.Active||!Diagnostic.OnMain||Runtime.Rules.IsEmpty||c.consumerState==null)return null;
   var nav=c.consumerState.navigator;var chore=c.chore as FetchChore;
   if(nav==null||chore==null||!Runtime.ByNavigator.ContainsKey(nav))return null;
   var s=new Scope{prior=current,nav=nav,chore=chore,version=Diagnostic.Version};current=s;return s;
  }
  internal static void Exit(Scope s){if(s!=null&&ReferenceEquals(current,s))current=s.prior;}
  internal static string Stats(){return " preflight_checks="+checks+" preflight_queries="+queries+" preflight_denied="+denied+" preflight_pass="+passed+" preflight_unknown="+unknown+" preflight_budget="+budget+" preflight_errors="+errors+" preflight_alternatives="+alternativeChecks+RetryFeedback.Stats()+" candidate_cache_hits="+cacheHits+" journey_queries="+journeyQueries+" journey_unknown="+journeyUnknown+" verification_deferred="+verificationDeferred+" queued_total="+queuedCount+" queued_pending="+queue.Count+" pumped="+pumped+" queue_stale="+stale+" queue_overflow="+overflow+" verified_pass="+verifiedPass+" unclassified="+unclassified;}
  static void Report(){long now=clock.ElapsedMilliseconds;if(now<nextReport)return;nextReport=now+10000;UnityEngine.Debug.Log("[MAC-PREFLIGHT] SUMMARY version="+Diagnostic.Version+Stats());}
  static bool PermitQuery(){
   long now=clock.ElapsedMilliseconds;if(now-window>=1000){window=now;spent=0;windowQueries=0;}
   if(spent>=24||windowQueries>=12)return false;
   windowQueries++;return true;
  }
  static CandidateKey Key(Navigator nav,FetchChore chore,Pickupable item,RouteKey route,bool stable){
   return new CandidateKey(route,nav.GetInstanceID(),stable?0:Grid.PosToCell(nav),stable?0:(int)nav.CurrentNavType,stable?0:(int)nav.flags,item.GetInstanceID(),chore.destination.GetInstanceID());
  }
  static void Enqueue(Scope scope,Pickupable item,RouteKey route){
   var id=Key(scope.nav,scope.chore,item,route,true);Pending old;
   if(queued.TryGetValue(id,out old)){old.requested=clock.ElapsedMilliseconds;old.chore=scope.chore;return;}
   if(queue.Count>=256){overflow++;return;}
   var p=new Pending{nav=scope.nav,chore=scope.chore,item=item,route=route,id=id,requested=clock.ElapsedMilliseconds};
   queued.Add(id,p);queue.Enqueue(p);queuedCount++;
  }
  static Verdict Evaluate(Navigator nav,FetchChore chore,Pickupable item,Cargo cargo,RouteKey route,CandidateKey key){
   long start=clock.ElapsedTicks;queries++;
   string reason="unknown";int visited=0,edges=0;Verdict result=Verdict.Unknown;
   try{
    var rawSrc=Diagnostic.StandCells(item,route.Source);var rawDst=Diagnostic.StandCells(chore.destination,route.Destination);
    int[] starts=PreflightPolicy.LegalStands(Runtime.Rules,rawSrc,route.Source,cargo,true,Grid.WidthInCells),ends=PreflightPolicy.LegalStands(Runtime.Rules,rawDst,route.Destination,cargo,false,Grid.WidthInCells);
    if(starts==null||ends==null)reason="missing_stands";
    else if(starts.Length==0||ends.Length==0){result=Verdict.Impossible;reason=starts.Length==0?"no_legal_pickup_stand":"no_legal_delivery_stand";}
    else {journeyQueries++;result=PickupRouteCheck.Check(nav,chore,cargo,starts,out visited,out edges,out reason);}
    if(result==Verdict.Impossible){
     denied++;
     if(denied<=30||denied%100==0)UnityEngine.Debug.Log("[MAC-PREFLIGHT] REJECT item="+item.GetInstanceID()+" nav="+nav.GetInstanceID()+" source="+route.Source+" dest="+route.Destination+" reason="+reason+" visited="+visited+" edges="+edges+" version="+route.Version);
    }else if(result==Verdict.Possible)passed++;
    else {unknown++;journeyUnknown++;}
   }catch(Exception e){errors++;if(errors<=5||errors%100==0)UnityEngine.Debug.LogWarning("[MAC-PREFLIGHT] unavailable "+e);}
   finally{spent+=Math.Max(1,(clock.ElapsedTicks-start)*1000/Stopwatch.Frequency);}
   cache.Put(key,result,clock.ElapsedMilliseconds);return result;
  }
  // Runs in existing Sim200ms on simulation thread. No worker Unity access.
  // FIFO makes pending candidates share the same existing query budget.
  internal static void Pump(){
   if(current!=null||queue.Count==0)return;
   if(!Ready())return;
   int inspected=0;
   while(queue.Count>0&&inspected++<8){
    var p=queue.Peek();
    try{
     RouteKey route;
     if(clock.ElapsedMilliseconds-p.requested>10000||p.nav==null||p.item==null||p.chore==null||p.chore.destination==null||
       !Runtime.ByNavigator.ContainsKey(p.nav)||!RetryFeedback.Key(p.chore,p.item,out route)||!route.Equals(p.route)){
      queue.Dequeue();queued.Remove(p.id);stale++;continue;
     }
     var key=Key(p.nav,p.chore,p.item,route,false);Verdict result;
     if(cache.TryGet(key,clock.ElapsedMilliseconds,out result)){queue.Dequeue();queued.Remove(p.id);continue;}
     if(!PermitQuery())return;
     queue.Dequeue();queued.Remove(p.id);
     Evaluate(p.nav,p.chore,p.item,PickupProtection.Describe(p.item.gameObject),route,key);pumped++;Report();return;
    }catch(Exception e){if(queue.Count>0&&ReferenceEquals(queue.Peek(),p))queue.Dequeue();queued.Remove(p.id);errors++;if(errors<=5)UnityEngine.Debug.LogWarning("[MAC-PREFLIGHT] pump unavailable "+e);}
   }
  }
  internal static bool Allow(Scope scope,Pickupable item){
   if(scope==null||item==null||!Runtime.Active||Runtime.Rules.IsEmpty||scope.version!=Diagnostic.Version)return true;
   bool memo;if(scope.checkedItems.TryGetValue(item,out memo))return memo;
   bool allow=true;checks++;
   try{
    if(!Ready()||scope.chore.destination==null||item.targetWorkable!=null&&!ReferenceEquals(item.targetWorkable,item)){unclassified++;return true;}
    var cargo=PickupProtection.Describe(item.gameObject);if(cargo==null){unclassified++;return true;}
    if(geometry.Profile(cargo)==0){passed++;return true;}
    RouteKey route;
    if(!RetryFeedback.Key(scope.chore,item,out route)){unclassified++;return true;}
    // Known affected ordinary candidate: no unverified first trip.
    allow=false;
    if(RetryFeedback.Blocked(route))return false;
    var key=Key(scope.nav,scope.chore,item,route,false);Verdict result;
    if(cache.TryGet(key,clock.ElapsedMilliseconds,out result)){
     cacheHits++;allow=CandidateAdmission.AllowAffected(result);if(allow)verifiedPass++;else if(result==Verdict.Unknown)verificationDeferred++;
     return allow;
    }
    if(queue.Count==0&&scope.checkedItems.Count<32&&PermitQuery()){
     result=Evaluate(scope.nav,scope.chore,item,cargo,route,key);
     allow=CandidateAdmission.AllowAffected(result);if(allow)verifiedPass++;else if(result==Verdict.Unknown)verificationDeferred++;
     return allow;
    }
    budget++;verificationDeferred++;Enqueue(scope,item,route);return false;
   }catch(Exception e){errors++;if(errors<=5||errors%100==0)UnityEngine.Debug.LogWarning("[MAC-PREFLIGHT] unavailable "+e);return allow;}
   finally{if(scope.checkedItems.Count<32)scope.checkedItems[item]=allow;Report();}
  }
  internal static bool AllowAlternative(Pickupable item,FetchChore chore){
   var scope=current;if(scope==null||!ReferenceEquals(scope.chore,chore))return true;
   alternativeChecks++;return Allow(scope,item);
  }
 }
 [HarmonyPatch]
 internal static class FetchPreconditionPatch {
  static MethodBase TargetMethod(){return FetchChore.IsFetchTargetAvailable.fn.Method;}
  static void Prefix(ref Chore.Precondition.Context __0,out Preflight.Scope __state){__state=Preflight.Enter(__0);}
  static void Postfix(ref Chore.Precondition.Context __0,Preflight.Scope __state,ref bool __result){
   try{if(__state!=null&&__result)__result=Preflight.Allow(__state,__0.data as Pickupable);}finally{Preflight.Exit(__state);}
  }
  static Exception Finalizer(Exception __exception,Preflight.Scope __state){Preflight.Exit(__state);return __exception;}
 }
 [HarmonyPatch(typeof(FetchManager),"IsFetchablePickup",new Type[]{typeof(Pickupable),typeof(FetchChore),typeof(Storage)})]
 internal static class FetchCandidatePatch {
  static void Postfix(Pickupable __0,FetchChore __1,ref bool __result){
   if(__result&&Preflight.current!=null)__result=Preflight.AllowAlternative(__0,__1);
  }
 }
}
