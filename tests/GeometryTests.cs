using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using MaterialAccessControl;
using MaterialGraphResearch;
public static class GeometryTests {
 static void Main(){
  const int w=64,n=w*w;
  var rules=new List<Rule>{
   new Rule(1,0,5,80,new[]{650,714},w),
   new Rule(2,1,-20,90,new[]{750,814},w),
   new Rule(3,2,5,80,new[]{900,901},w),
   new Rule(2,0,0,100,new[]{1700,1701},w)
  };
  var map=new ConcurrentDictionary<int,Rule>();
  foreach(var r in rules)foreach(int c in r.cells)map[c]=r;
  var geo=new GateGeometry(w,n,rules);
  var rng=new Random(111);
  int checks=0,positives=0;
  for(int i=0;i<100000;i++){
   Rule r=rules[rng.Next(rules.Count)];
   int anchor=r.cells[rng.Next(r.cells.Length)];
   int sx=anchor%w+rng.Next(-4,5),sy=anchor/w+rng.Next(-4,5);
   int dx=rng.Next(-8,9),dy=rng.Next(-8,9);
   int tx=sx+dx,ty=sy+dy;
   if(sx<0||sx>=w||sy<0||sy>=w||tx<0||tx>=w||ty<0||ty>=w)continue;
   int s=sy*w+sx,t=ty*w+tx;
   float low=rng.Next(-100,150),high=low+rng.Next(0,60);
   var cargo=new Cargo(rng.Next(10)!=0,rng.Next(2)==0,rng.Next(10)!=0,low,high);
   ulong profile=geo.Profile(cargo);
   bool expected=RoutePolicy.DenySegment(map,cargo,s,t,w);
   bool actual=(geo.Segment(s,t)&profile)!=0;
   if(expected!=actual)throw new Exception("Segment mismatch "+i+" "+s+" "+t);
   checks++;if(actual)positives++;
   int ox=rng.Next(-4,5),oy=rng.Next(-4,5);
   int span=Math.Max(Math.Abs(dx),Math.Abs(dy));
   bool off=span>0&&span<=8&&sx+ox>=0&&sx+ox<w&&sy+oy>=0&&RoutePolicy.DenyAt(map,cargo,s,(sy+oy)*w+sx+ox,dx,dy,w);
   actual=(geo.Offset(s,t,ox,oy)&profile)!=0;
   if(off!=actual)throw new Exception("Offset mismatch "+i);
   checks++;if(actual)positives++;
  }
  Console.WriteLine("GEOMETRY PARITY comparisons="+checks+" denied="+positives+" mismatches=0");
  var tooMany=new List<Rule>();for(int i=0;i<65;i++)tooMany.Add(new Rule(1,0,0,80,new[]{i},w));
  try{new GateGeometry(w,n,tooMany);throw new Exception("Should reject unsupported bitset size");}catch(ArgumentException){Console.WriteLine("PASS 65 gates rejected for caller fail-open");}
 }
}
