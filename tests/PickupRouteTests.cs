using System;
using System.Collections.Generic;
using MaterialAccessControl;
using MaterialGraphResearch;
class PickupRouteTests {
 static int n;
 static void Check(bool ok,string msg){if(!ok)throw new Exception("FAIL "+msg);n++;Console.WriteLine("PASS "+msg);}
 static int S(int c,int m,int f){return PickupState.Encode(c,m,f);}
 static void Main(){
  var states=new HashSet<int>();
  for(int c=0;c<17;c++)for(int m=0;m<16;m++)for(int f=0;f<32;f++){
   int a=S(c,m,f);if(!states.Add(a)||PickupState.Cell(a)!=c||PickupState.Mode(a)!=m||PickupState.Equipment(a)!=f)throw new Exception("state alias");
  }
  Check(states.Count==17*512,"mode and suit flag state encoding is bijective");
  int max=int.MaxValue/PickupState.Stride-1;
  Check(PickupState.Cell(S(max,15,31))==max,"large map state encoding");
  var graph=new List<Arc>{new Arc(S(0,0,8),S(1,0,8)),new Arc(S(1,0,8),S(2,0,8),1),new Arc(S(1,0,10),S(2,5,10))};
  var r=GuidedSearch.Compare(new[]{S(0,0,8)},new[]{S(2,0,8),S(2,5,10)},100,v=>Math.Abs(PickupState.Cell(v)-2),(v,filtered,a,b)=>{
   foreach(var e in graph)if(e.From==v){if(filtered&&e.Blockers!=0)b.Add(e.To);else a.Add(e.To);}return true;
  },()=>false,()=>true);
  Check(r.Verdict==Verdict.Impossible,"imaginary jetpack bypass is excluded");
  graph.Add(new Arc(S(1,0,8),S(1,0,10)));
  r=GuidedSearch.Compare(new[]{S(0,0,8)},new[]{S(2,0,8),S(2,5,10)},100,v=>Math.Abs(PickupState.Cell(v)-2),(v,filtered,a,b)=>{
   foreach(var e in graph)if(e.From==v){if(filtered&&e.Blockers!=0)b.Add(e.To);else a.Add(e.To);}return true;
  },()=>false,()=>true);
  Check(r.Verdict==Verdict.Possible,"explicit suit acquisition permits legal bypass");
  Check(RetryPolicy.MatchesEnd(false,false,0,42,26,26),"native cancellation remains eligible for feedback");
  Console.WriteLine("PASS TOTAL "+n);
 }
}
