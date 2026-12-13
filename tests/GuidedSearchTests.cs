using System;
using System.Collections.Generic;
using MaterialGraphResearch;
class GuidedSearchTests {
 static int passed;
 static void Check(bool ok,string s){if(!ok)throw new Exception("FAIL "+s);passed++;Console.WriteLine("PASS "+s);}
 static GuidedSearch.Result Run(int[] s,int[] t,List<Arc> arcs,ulong mask,int limit=100,bool clean=true,bool expired=false,bool incomplete=false){
  return GuidedSearch.Compare(s,t,limit,v=>Math.Abs(v-t[0]),(v,filtered,a,b)=>{
   if(incomplete)return false;
   foreach(var e in arcs)if(e.From==v){if(filtered&&(e.Blockers&mask)!=0)b.Add(e.To);else a.Add(e.To);}
   return true;
  },()=>expired,()=>clean);
 }
 static void Main(){
  var chain=new List<Arc>{new Arc(0,1),new Arc(1,2,1),new Arc(2,3)};
  var r=Run(new[]{0},new[]{3},chain,1);
  Check(r.Verdict==Verdict.Impossible&&r.Visited==3&&r.FilteredVisited==2&&r.Boundary==1&&r.Blocked==1,"blocked route and no repeated expansion");
  Check(Run(new[]{0},new[]{3},chain,0).Verdict==Verdict.Possible,"unfiltered path");
  Check(Run(new[]{0},new[]{1},chain,1).Verdict==Verdict.Possible,"same side");
  Check(Run(new[]{3},new[]{0},chain,1).Reason=="baseline_unreachable","baseline unreachable is Unknown");
  Check(Run(new[]{0},new[]{3},chain,1,100,false).Reason=="dirty_negative","dirty negative not asserted");
  Check(Run(new[]{0},new[]{3},chain,1,1).Reason=="search_budget","filtered budget");
  Check(Run(new[]{0},new[]{3},chain,1,2).Reason=="baseline_budget","shared budget");
  Check(Run(new[]{0},new[]{3},chain,1,100,true,true).Verdict==Verdict.Unknown,"expired");
  Check(Run(new[]{0},new[]{3},chain,1,100,true,false,true).Verdict==Verdict.Unknown,"incomplete links");
  Check(Run(new[]{0,3},new[]{3},chain,1).Verdict==Verdict.Possible,"same stand cell");
  Check(Run(new[]{0,2},new[]{3},chain,1).Verdict==Verdict.Possible,"multiple source positions");
  Check(Run(new[]{0},new[]{1,3},chain,1).Verdict==Verdict.Possible,"multiple target positions");
  Check(Run(new[]{0},new[]{2},chain,1).Verdict==Verdict.Impossible,"target is boundary");
  chain.Add(new Arc(1,4));chain.Add(new Arc(4,3));
  Check(Run(new[]{0},new[]{3},chain,1).Verdict==Verdict.Possible,"detour even away from target");
  // Same physical cell but incompatible navigation modes: collapsed graph
  // invents a bypass, typed graph correctly detects the only blocked route.
  var typed=new List<Arc>{new Arc(0,16),new Arc(17,32),new Arc(16,32,1)};
  Check(Run(new[]{0},new[]{32},typed,1).Verdict==Verdict.Impossible,"typed nav states prevent artificial mode switch");
  var projected=new List<Arc>{new Arc(0,1),new Arc(1,2),new Arc(1,2,1)};
  Check(Run(new[]{0},new[]{2},projected,1).Verdict==Verdict.Possible,"cell projection reproduces false bypass");
  typed.Add(new Arc(16,17));
  Check(Run(new[]{0},new[]{32},typed,1).Verdict==Verdict.Possible,"explicit legal nav mode switch allowed");
  var rng=new Random(12345);
  for(int j=0;j<10000;j++){
   int n=rng.Next(2,40);var a=new List<Arc>();for(int k=0;k<rng.Next(1,150);k++)a.Add(new Arc(rng.Next(n),rng.Next(n),(ulong)rng.Next(4)));
   int[] s={rng.Next(n),rng.Next(n)},t={rng.Next(n),rng.Next(n)};ulong mask=(ulong)rng.Next(4);
   var oracle=new TransportGraph(n,a);
   var f=oracle.Query(s,t,mask);var b=oracle.Query(s,t,0);
   var expected=f==Verdict.Possible?Verdict.Possible:b==Verdict.Possible?Verdict.Impossible:Verdict.Unknown;
   r=Run(s,t,a,mask,100);
   if(r.Verdict!=expected||r.Visited>n)throw new Exception("random mismatch "+j);
  }
  Check(true,"10000 randomized filtered/unfiltered graph comparisons and no repeat expansion");
  int w=475,h=474,target=w*h-1;Func<int,List<int>,bool> expand=(v,a)=>{
   if(v%w>0)a.Add(v-1);if(v%w<w-1)a.Add(v+1);if(v>=w)a.Add(v-w);if(v/w<h-1)a.Add(v+w);return true;
  };
  int old;var bf=LiveSearch.Query(new[]{0},new[]{target},20000,expand,()=>false,out old);
  r=GuidedSearch.Compare(new[]{0},new[]{target},20000,v=>w-1-v%w+h-1-v/w,(v,f,a,b)=>expand(v,a),()=>false,()=>true);
  Check(bf==Verdict.Unknown&&r.Verdict==Verdict.Possible&&r.Visited==w+h-2,"large open grid goal-directed search");
  Console.WriteLine("BENCH nodes_bfs="+old+" nodes_guided="+r.Visited+" cells="+(w*h));
  Console.WriteLine("PASS TOTAL "+passed);
 }
}
