using System;
using System.Collections.Generic;
namespace MaterialAccessControl {
 internal struct RouteKey : IEquatable<RouteKey> {
  internal readonly int Source,Destination,Element,Version;
  internal readonly ulong Profile;
  internal RouteKey(int s,int d,int e,int v,ulong p){Source=s;Destination=d;Element=e;Version=v;Profile=p;}
  public bool Equals(RouteKey other){return Source==other.Source&&Destination==other.Destination&&Element==other.Element&&Version==other.Version&&Profile==other.Profile;}
  public override bool Equals(object obj){return obj is RouteKey&&Equals((RouteKey)obj);}
  public override int GetHashCode(){unchecked{return (((Source*397^Destination)*397^Element)*397^Version)*397^Profile.GetHashCode();}}
 }
 internal sealed class RetryPolicy {
  sealed class Entry {internal int strikes;internal long until,last;}
  readonly Dictionary<RouteKey,Entry> entries=new Dictionary<RouteKey,Entry>();
  readonly int cap;
  internal RetryPolicy(int max){cap=max;}
  internal int Count{get{return entries.Count;}}
  // Native Delivery.Cleanup calls FetchAreaEnd(null,null,false). The
  // exact chore attempt supplies the worker identity on that failure path.
  internal static bool MatchesEnd(bool success,bool hasDriver,int driverNav,int recordedNav,int attemptVersion,int currentVersion){
   return attemptVersion==currentVersion&&(hasDriver?driverNav==recordedNav:!success);
  }
  internal void Clear(){entries.Clear();}
  internal bool Blocked(RouteKey key,long now){Entry e;return entries.TryGetValue(key,out e)&&now<e.until;}
  internal bool NeedsVerification(RouteKey key,long now){Entry e;return entries.TryGetValue(key,out e)&&now>=e.until&&now-e.until<30000;}
  internal void Success(RouteKey key){entries.Remove(key);}
  internal int Fail(RouteKey key,long now,bool evidence){
   if(!evidence||key.Profile==0)return 0;
   Entry e;
   if(!entries.TryGetValue(key,out e)){
    if(entries.Count>=cap){
     // Evict only oldest entry, not every other blocked route.
     RouteKey oldest=default(RouteKey);long t=long.MaxValue;
     foreach(var pair in entries)if(pair.Value.last<t){oldest=pair.Key;t=pair.Value.last;}
     entries.Remove(oldest);
    }
    entries[key]=e=new Entry();
   }
   if(now<e.until)return (int)(e.until-now); // coalesce concurrent failures
   if(now-e.until>180000)e.strikes=0;
   e.strikes=Math.Min(4,e.strikes+1);
   int delay=e.strikes==1?15000:e.strikes==2?60000:e.strikes==3?180000:300000;
   e.last=now;e.until=now+delay;return delay;
  }
 }
}
