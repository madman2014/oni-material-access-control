using System;
using System.Collections.Concurrent;
using MaterialAccessControl;
class TransferTests{
 static int n;
 static void Check(bool b,string s){if(!b)throw new Exception("FAIL "+s);n++;Console.WriteLine("PASS "+s);}
 static void Main(){
  var r=new ConcurrentDictionary<int,Rule>();
  var v=new Cargo(true,true,true,20,20);var clean=new Cargo(true,false,true,20,20);
  var hot=new Cargo(true,false,true,90,90);var cold=new Cargo(true,false,true,0,0);
  int w=1160,g=119707;var cells=new[]{g,g+w};
  Action<int,int> set=(mask,dir)=>{r.Clear();foreach(int c in cells)r[c]=new Rule(mask,dir,5,80,cells,w);};
  Func<Cargo,int,int,bool> denied=(c,a,b)=>TransferPolicy.Deny(r,c,a,b,w);
  set(3,0);
  Check(denied(v,g-1,g+1),"left-to-right pickup across actual logged door");
  Check(denied(v,g+1,g-1),"right-to-left pickup across actual logged door");
  Check(denied(v,g-1,g),"pickup while standing in doorway");
  Check(denied(v,g,g-1),"item inside doorway cannot transfer out");
  Check(denied(v,g,g),"same-cell pickup inside doorway");
  Check(!denied(v,g-3,g-1),"same left side");
  Check(!denied(v,g+3,g+1),"same right side");
  Check(!denied(v,g-1,g-1),"ordinary same cell pickup");
  Check(!denied(clean,g-1,g+1),"compliant material");
  Check(denied(hot,g-1,g+1),"hot cargo transfer");
  Check(denied(cold,g+1,g-1),"cold cargo transfer");
  Check(denied(v,g+w-1,g+w+1),"upper tile");
  Check(!denied(v,g+3*w-1,g+3*w+1),"unrelated floor");
  Check(!denied(v,g-1,g+20),"nonlocal operation not classified");
  set(1,1);
  Check(denied(v,g+1,g-1),"leftward filter cargo direction");
  Check(!denied(v,g-1,g+1),"leftward filter reverse allowed");
  set(1,2);
  Check(!denied(v,g+1,g-1),"rightward filter reverse allowed");
  Check(denied(v,g-1,g+1),"rightward filter cargo direction");
  set(2,0);Check(!denied(v,g-1,g+1),"temperature only permits in-range volatile");
  Check(denied(hot,g-1,g+1),"temperature-only hot blocked");
  set(0,0);Check(!denied(v,g-1,g+1),"disabled");
  r.Clear();var horizontal=new[]{g,g+1};foreach(int c in horizontal)r[c]=new Rule(1,0,5,80,horizontal,w);
  Check(denied(v,g-w,g+w),"rotated door upwards");
  Check(denied(v,g+w,g-w),"rotated door downwards");
  Check(!denied(v,g-w-1,g-w+2),"rotated door same side");
  Console.WriteLine("PASS TOTAL "+n);
 }
}
