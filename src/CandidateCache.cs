using System;
using System.Collections.Generic;
using MaterialGraphResearch;
namespace MaterialAccessControl {
 internal struct CandidateKey : IEquatable<CandidateKey> {
  readonly RouteKey route;
  readonly int worker,origin,mode,flags,item,dest;
  internal CandidateKey(RouteKey r,int n,int c,int m,int f,int i,int d){route=r;worker=n;origin=c;mode=m;flags=f;item=i;dest=d;}
  public bool Equals(CandidateKey k){return route.Equals(k.route)&&worker==k.worker&&origin==k.origin&&mode==k.mode&&flags==k.flags&&item==k.item&&dest==k.dest;}
  public override bool Equals(object o){return o is CandidateKey&&Equals((CandidateKey)o);}
  public override int GetHashCode(){unchecked{return ((((((route.GetHashCode()*397^worker)*397^origin)*397^mode)*397^flags)*397^item)*397^dest);}}
 }
 internal sealed class CandidateCache {
  struct Entry {internal Verdict verdict;internal long expires;}
  readonly Dictionary<CandidateKey,Entry> data=new Dictionary<CandidateKey,Entry>();
  readonly int cap;
  internal CandidateCache(int capacity){cap=capacity;}
  internal void Clear(){data.Clear();}
  internal bool TryGet(CandidateKey key,long now,out Verdict verdict){
   Entry e;if(data.TryGetValue(key,out e)&&now<e.expires){verdict=e.verdict;return true;}
   data.Remove(key);verdict=Verdict.Unknown;return false;
  }
  internal void Put(CandidateKey key,Verdict v,long now){
   if(data.Count>=cap&&!data.ContainsKey(key)){
    CandidateKey oldest=default(CandidateKey);long t=long.MaxValue;
    foreach(var pair in data)if(pair.Value.expires<t){t=pair.Value.expires;oldest=pair.Key;}
    data.Remove(oldest);
   }
   data[key]=new Entry{verdict=v,expires=now+(v==Verdict.Impossible?10000:v==Verdict.Possible?2000:1000)};
  }
 }
 internal static class CandidateAdmission {
  internal static bool AllowAffected(Verdict verdict){return verdict==Verdict.Possible;}
 }
 internal static class JourneyState {
  internal static int Encode(int state,bool carrying,int phaseSize){return state+(carrying?phaseSize:0);}
  internal static int Navigation(int state,int phaseSize){return state%phaseSize;}
  internal static bool Carrying(int state,int phaseSize){return state>=phaseSize;}
 }
}
