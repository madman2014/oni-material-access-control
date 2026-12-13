using System;
using System.Collections.Generic;
using MaterialAccessControl;
using MaterialGraphResearch;
class JourneyTests{
 static int n;
 static void Check(bool b,string s){if(!b)throw new Exception("FAIL "+s);n++;Console.WriteLine("PASS "+s);}
 static int S(int c,bool carry){return JourneyState.Encode(PickupState.Encode(c,0,8),carry,5120);}
 static Verdict Run(List<Arc> arcs,int source,int dest,bool clean=true){
  return GuidedSearch.Compare(new[]{source},new[]{dest},100,v=>0,(v,filtered,a,b)=>{
   foreach(var e in arcs)if(e.From==v){if(filtered&&e.Blockers!=0)b.Add(e.To);else a.Add(e.To);}return true;
  },()=>false,()=>clean).Verdict;
 }
 static void Main(){
  Check(JourneyState.Navigation(S(3,true),5120)==PickupState.Encode(3,0,8)&&JourneyState.Carrying(S(3,true),5120)&&!JourneyState.Carrying(S(3,false),5120),"phase states distinct and reversible");
  var a=new List<Arc>{new Arc(S(0,false),S(1,false)),new Arc(S(1,false),S(2,false)),new Arc(S(2,false),S(2,true)),new Arc(S(2,true),S(1,true),1),new Arc(S(1,true),S(0,true))};
  Check(Run(a,S(0,false),S(0,true))==Verdict.Impossible,"can walk to source but cannot return with cargo");
  Check(Run(a,S(0,false),S(0,true),false)==Verdict.Unknown,"dirty graph cannot prove negative");
  a.Add(new Arc(S(2,true),S(3,true)));a.Add(new Arc(S(3,true),S(0,true)));
  Check(Run(a,S(0,false),S(0,true))==Verdict.Possible,"legal cargo detour preserves task");
  Check(Run(a,S(0,false),S(2,false))==Verdict.Possible,"empty approach unaffected");
  Check(Run(a,S(0,false),S(4,true))==Verdict.Unknown,"unreachable baseline not attributed to door");
  var route=new RouteKey(2,0,42,5,1);var key=new CandidateKey(route,123,0,0,8,9,10);var cache=new CandidateCache(2);Verdict v;
  cache.Put(key,Verdict.Impossible,100);
  Check(cache.TryGet(key,101,out v)&&v==Verdict.Impossible,"negative cache rejects repeated candidate");
  Check(!cache.TryGet(new CandidateKey(route,124,0,0,8,9,10),101,out v),"another worker independent");
  Check(!cache.TryGet(new CandidateKey(route,123,1,0,8,9,10),101,out v),"worker movement invalidates key");
  Check(!cache.TryGet(new CandidateKey(route,123,0,0,10,9,10),101,out v),"equipment change invalidates key");
  Check(!cache.TryGet(new CandidateKey(new RouteKey(2,0,42,6,1),123,0,0,8,9,10),101,out v),"rule change invalidates key");
  Check(!cache.TryGet(key,10100,out v),"negative cache expires");
  cache.Put(key,Verdict.Unknown,11000);Check(cache.TryGet(key,11001,out v)&&v==Verdict.Unknown&&!cache.TryGet(key,12000,out v),"unknown cached briefly only");
  var retry=new RetryPolicy(4);retry.Fail(route,100,true);
  Check(!retry.NeedsVerification(route,15099)&&retry.NeedsVerification(route,15100),"bounded post cooldown verification");
  Check(!retry.NeedsVerification(route,45100),"verification cannot indefinitely suppress route");
  retry.Success(route);Check(!retry.NeedsVerification(route,15101),"success clears verification");
  Check(CandidateAdmission.AllowAffected(Verdict.Possible),"verified legal route admitted");
  Check(!CandidateAdmission.AllowAffected(Verdict.Impossible),"first impossible route rejected");
  Check(!CandidateAdmission.AllowAffected(Verdict.Unknown),"unverified first route deferred without dispatch");
  Console.WriteLine("PASS TOTAL "+n);
 }
}
