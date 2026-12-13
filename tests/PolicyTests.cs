using System;
using System.Collections.Concurrent;
using MaterialAccessControl;
public static class Tests {
 static int n;
 static void Check(bool expected,bool actual,string name) {
  if(expected!=actual) throw new Exception("FAIL "+name+" expected="+expected+" actual="+actual);
  n++; Console.WriteLine("PASS "+name);
 }
 static void Main() {
  var empty=new Cargo(false,false,false,0,0);
  var plain=new Cargo(true,false,true,20,25);
  var offgas=new Cargo(true,true,true,20,25);
  var hot=new Cargo(true,false,true,20,81);
  var cold=new Cargo(true,false,true,4,25);
  var edge=new Cargo(true,false,true,5,80);
  var unknown=new Cargo(true,false,false,0,0);
  const int w=100; int a=1010,b=1011,d=1012;
  var rules=new ConcurrentDictionary<int,Rule>();
  Func<Cargo,int,int,bool> deny=(c,s,t)=>RoutePolicy.DenySegment(rules,c,s,t,w);
  Action<int,int> set=(m,dir)=>{rules.Clear(); var r=new Rule(m,dir,5,80,new[]{b,b+w},w);rules[b]=r;rules[b+w]=r;};
  set(3,0);
  Check(false,deny(empty,a,b),"empty always passes");
  Check(false,deny(plain,a,b),"ordinary cargo passes");
  Check(true,deny(offgas,a,b),"volatile rightward");
  Check(true,deny(offgas,d,b),"volatile leftward");
  Check(true,deny(hot,a,b),"hot cargo");
  Check(true,deny(cold,a,b),"cold cargo");
  Check(false,deny(edge,a,b),"inclusive bounds");
  Check(false,deny(unknown,a,b),"missing temperature fail open");
  Check(true,deny(offgas,a,d),"cross-door transition");
  Check(true,deny(offgas,a-w,b-w),"head cell entry");
  Check(false,deny(offgas,b,d),"escape from door");
  Check(false,deny(offgas,b-w,d-w),"escape from head occupancy");
  Check(false,deny(offgas,a,a+w),"vertical along-side movement");
  Check(false,deny(offgas,a,a-1),"unrelated movement");
  Check(false,deny(offgas,a,a+10),"long-range transport exempt");
  Check(false,deny(offgas,a,a),"stationary transition");
  Check(false,deny(offgas,-1,b),"invalid cell");
  set(1,0); Check(false,deny(hot,a,b),"volatile only ignores heat"); Check(true,deny(offgas,a,b),"volatile only rejects offgas");
  set(2,0); Check(false,deny(offgas,a,b),"temperature only ignores offgas"); Check(true,deny(hot,a,b),"temperature only rejects heat");
  set(3,1); Check(false,deny(offgas,a,b),"left only allows right"); Check(true,deny(offgas,d,b),"left only rejects left");
  set(3,2); Check(true,deny(offgas,a,b),"right only rejects right"); Check(false,deny(offgas,d,b),"right only allows left");
  set(0,0); Check(false,deny(offgas,a,b),"disabled");
  rules.Clear(); var h=new Rule(3,2,5,80,new[]{b,d},w); rules[b]=h;rules[d]=h;
  Check(true,deny(offgas,b-w,b),"rotated upward rejected");
  Check(false,deny(offgas,b+w,b),"rotated downward allowed");
  Check(false,deny(offgas,b,b+w),"rotated escape");
  Check(false,deny(offgas,a,b),"rotated sideways ignored");
  Check(false,RoutePolicy.DenyAt(rules,offgas,b+w,b,0,1,w),"offset behind source ignored");
  foreach(string name in new[]{"SlimeMold","ToxicSand","OxyRock","BleachStone","DirtyWater"}) Check(true,Policy.IsVolatileName(name),"volatile "+name);
  Check(false,Policy.IsVolatileName("Water"),"clean water");
  Check(false,Policy.IsVolatileName("Granite"),"granite");
  Check(true,Policy.Clamp(100,5,80)==80,"clamp upper");
  Check(true,Policy.Clamp(-20,5,80)==5,"clamp lower");
  Console.WriteLine("ALL "+n+" ASSERTIONS PASSED");
 }
}
