using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Diagnostics;
using HarmonyLib;
using MaterialGraphResearch;
namespace MaterialAccessControl {
 internal static class RetryFeedback {
  static readonly Stopwatch clock=Stopwatch.StartNew();
  static readonly ConcurrentDictionary<int,long> evidence=new ConcurrentDictionary<int,long>();
  static readonly RetryPolicy policy=new RetryPolicy(4096);
  sealed class Attempt {internal RouteKey key;internal int proxy,nav,item;internal long initial,started;}
  static readonly Dictionary<FetchChore,Attempt> attempts=new Dictionary<FetchChore,Attempt>();
  static readonly Dictionary<FetchChore,int> active=new Dictionary<FetchChore,int>();
  static int version=int.MinValue;static GateGeometry geometry;
  static long learned,rejected,unconfirmed,successes,begun,nullFailures,unmatched,mismatched;
  internal static void Reset(){evidence.Clear();policy.Clear();attempts.Clear();active.Clear();version=int.MinValue;geometry=null;learned=rejected=unconfirmed=successes=begun=nullFailures=unmatched=mismatched=0;}
  internal static string Stats(){return " retry_learned="+learned+" retry_rejected="+rejected+" retry_unconfirmed="+unconfirmed+" retry_success="+successes+" retry_entries="+policy.Count+" retry_begun="+begun+" retry_null_failures="+nullFailures+" retry_unmatched="+unmatched+" retry_mismatch="+mismatched;}
  static bool Ready(){
   if(!Runtime.Active||!Diagnostic.OnMain)return false;
   if(version!=Diagnostic.Version){
    version=Diagnostic.Version;policy.Clear();attempts.Clear();active.Clear();geometry=null;
    var rules=new List<Rule>(new HashSet<Rule>(Runtime.Rules.Values));rules.Sort((a,b)=>a.cells[0].CompareTo(b.cells[0]));
    if(rules.Count>0&&rules.Count<=64)geometry=new GateGeometry(Grid.WidthInCells,Grid.CellCount,rules);
   }
   return geometry!=null;
  }
  internal static bool Key(FetchChore chore,Pickupable item,out RouteKey key){
   key=default(RouteKey);
   if(!Ready()||chore==null||chore.destination==null||item==null)return false;
   if(item.targetWorkable!=null&&!ReferenceEquals(item.targetWorkable,item))return false;
   var pe=item.GetComponent<PrimaryElement>();if(pe==null)return false;
   var cargo=PickupProtection.Describe(item.gameObject);ulong profile=geometry.Profile(cargo);if(profile==0)return false;
   int src=Grid.PosToCell(item),dst=chore.destination.GetCell();
   if(!Grid.IsValidCell(src)||!Grid.IsValidCell(dst))return false;
   key=new RouteKey(src,dst,(int)pe.ElementID,version,profile);return true;
  }
  static int Proxy(Navigator nav){
   if(nav==null)return -1;
   var identity=nav.GetComponent<MinionIdentity>();if(identity==null||identity.assignableProxy==null)return -1;
   var p=identity.assignableProxy.Get();if(p==null)return -1;
   var id=p.GetComponent<KPrefabID>();return id==null?-1:id.InstanceID;
  }
  static long Count(int proxy){long n;return evidence.TryGetValue(proxy,out n)?n:0;}
  internal static void Note(int proxy){if(proxy!=-1)evidence.AddOrUpdate(proxy,1,(k,v)=>v+1);}
  internal static void Note(Navigator nav){if(Diagnostic.OnMain)Note(Proxy(nav));}
  internal static void Forget(int proxy){long n;evidence.TryRemove(proxy,out n);}
  internal static bool NeedsVerification(RouteKey key){return policy.NeedsVerification(key,clock.ElapsedMilliseconds);}
  internal static bool Blocked(RouteKey key){
   if(!policy.Blocked(key,clock.ElapsedMilliseconds))return false;
   long n=++rejected;if(n<=30||n%1000==0)UnityEngine.Debug.Log("[MAC-RETRY] REJECT source="+key.Source+" dest="+key.Destination+" element="+key.Element+" count="+n+" version="+key.Version);
   return true;
  }
  internal static void Begin(FetchChore chore,Chore.Precondition.Context context){
   if(!Runtime.Active||!Diagnostic.OnMain||context.consumerState==null)return;
   var nav=context.consumerState.navigator;if(nav==null||!Runtime.ByNavigator.ContainsKey(nav))return;
   if(!Ready())return;
   if(active.Count>=1024){attempts.Clear();active.Clear();}
   active[chore]=nav.GetInstanceID();
   var item=context.data as Pickupable; RouteKey key;if(!Key(chore,item,out key))return;
   int proxy=Proxy(nav);if(proxy==-1)return;

   begun++;attempts[chore]=new Attempt{key=key,proxy=proxy,nav=nav.GetInstanceID(),item=item.GetInstanceID(),initial=Count(proxy),started=clock.ElapsedMilliseconds};
  }
  // Only the exact item and sole active native delivery for this navigator.
  // Ambiguous multi-fetch is left to the established physical guards.
  internal static bool TryPickup(Navigator nav,Pickupable item,out FetchChore chore,out RouteKey key){
   chore=null;key=default(RouteKey);if(!Ready()||nav==null||item==null)return false;
   int id=nav.GetInstanceID(),count=0;
   foreach(var entry in active)if(entry.Value==id){count++;if(count>1)return false;chore=entry.Key;}
   if(count!=1||chore==null)return false;
   Attempt a;if(!attempts.TryGetValue(chore,out a)||a.item!=item.GetInstanceID())return false;
   RouteKey live;if(!Key(chore,item,out live)||!live.Equals(a.key))return false;
   key=live;return true;
  }
  internal static void End(FetchChore chore,ChoreDriver driver,bool success){
   if(!Diagnostic.OnMain||!Runtime.Active||!Ready())return;
   active.Remove(chore);
   Attempt a;if(!attempts.TryGetValue(chore,out a)){unmatched++;return;}attempts.Remove(chore);
   var nav=driver==null?null:driver.GetComponent<Navigator>();
   if(!RetryPolicy.MatchesEnd(success,driver!=null,nav==null?0:nav.GetInstanceID(),a.nav,a.key.Version,version)){mismatched++;return;}
   if(driver==null&&!success)nullFailures++;
   if(success){policy.Success(a.key);successes++;return;}
   long now=clock.ElapsedMilliseconds,delta=Count(a.proxy)-a.initial;
   int delay=policy.Fail(a.key,now,delta>0&&now-a.started<=180000);
   if(delay==0){unconfirmed++;return;}
   long n=++learned;
   if(n<=50||n%100==0)UnityEngine.Debug.Log("[MAC-RETRY] LEARN source="+a.key.Source+" dest="+a.key.Destination+" element="+a.key.Element+" nav="+a.nav+" null_driver="+(driver==null)+" evidence="+delta+" cooldown_ms="+delay+" count="+n+" version="+version);
  }
 }
 [HarmonyPatch(typeof(FetchChore),"FetchAreaBegin")]
 internal static class RetryBeginPatch {
  static void Prefix(FetchChore __instance,Chore.Precondition.Context __0){try{RetryFeedback.Begin(__instance,__0);}catch(Exception e){Enforcement.Error(e);}}
 }
 [HarmonyPatch(typeof(FetchChore),"FetchAreaEnd")]
 internal static class RetryEndPatch {
  static void Prefix(FetchChore __instance,ChoreDriver __0,bool __2){try{RetryFeedback.End(__instance,__0,__2);}catch(Exception e){Enforcement.Error(e);}}
 }
}
