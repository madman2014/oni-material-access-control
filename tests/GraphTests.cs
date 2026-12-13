using System;
using System.Collections.Generic;
using System.Diagnostics;
using MaterialGraphResearch;
public static class GraphTests {
 static int tests;
 static void Check(bool b,string name){if(!b)throw new Exception("FAIL "+name);tests++;Console.WriteLine("PASS "+name);}
 static Verdict Q(TransportGraph g,int s,int t,ulong p,int b=1000000){return g.Query(new[]{s},new[]{t},p,b);}
 static bool Ref(int n,List<Arc> e,int s,int t,ulong p){
  var seen=new bool[n];var q=new Queue<int>();q.Enqueue(s);seen[s]=true;
  while(q.Count>0){int u=q.Dequeue();if(u==t)return true;
   foreach(var a in e)if(a.From==u&&(a.Blockers&p)==0&&!seen[a.To]){seen[a.To]=true;q.Enqueue(a.To);}}
  return false;
 }
 static void Pair(List<Arc> e,int a,int b,ulong ab=0,ulong ba=0){e.Add(new Arc(a,b,ab));e.Add(new Arc(b,a,ba));}
 static void Main(){
  var edges=new List<Arc>();Pair(edges,0,1);Pair(edges,1,2,1,0);Pair(edges,2,3,0,1);Pair(edges,3,4);
  var g=new TransportGraph(5,edges);
  Check(g.ComponentCount==3,"door exit must not merge both sides");
  Check(Q(g,0,4,0)==Verdict.Possible,"ordinary cargo crosses");
  Check(Q(g,0,4,1)==Verdict.Impossible,"volatile blocked left to right");
  Check(Q(g,4,0,1)==Verdict.Impossible,"volatile blocked right to left");
  Check(Q(g,2,0,1)==Verdict.Possible,"door occupant can leave");
  Check(Q(g,2,4,1)==Verdict.Possible,"door occupant can leave other side");
  Check(Q(g,0,1,1)==Verdict.Possible,"same side delivery");
  Check(g.Query(new[]{0,4},new[]{3},1)==Verdict.Possible,"multiple pickup positions");
  Check(g.Query(new[]{0},new[]{4,1},1)==Verdict.Possible,"multiple delivery positions");
  Check(g.Query(new[]{0},new int[0],1)==Verdict.Unknown,"missing endpoints fail open");
  Check(Q(g,-1,4,1)==Verdict.Unknown,"invalid cell fail open");
  var one=new List<Arc>();Pair(one,0,1,1,0);Pair(one,1,2);
  g=new TransportGraph(3,one);
  Check(Q(g,0,2,1)==Verdict.Impossible,"one-way deny");
  Check(Q(g,2,0,1)==Verdict.Possible,"one-way permit");
  Pair(one,0,2);g=new TransportGraph(3,one);
  Check(Q(g,0,2,1)==Verdict.Possible,"alternate route restores reachability");
  edges=new List<Arc>{new Arc(0,1,1),new Arc(1,2,2)};
  g=new TransportGraph(3,edges);
  Check(Q(g,0,2,1)==Verdict.Impossible,"first filter blocks");
  Check(Q(g,0,2,2)==Verdict.Impossible,"second filter blocks");
  Check(Q(g,0,2,3)==Verdict.Impossible,"both filters block");
  Check(Q(g,0,2,0)==Verdict.Possible,"all permit");
  g=new TransportGraph(3,edges);
  Check(Q(g,0,2,0,0)==Verdict.Unknown,"budget exhaustion is unknown");
  Check(g.CacheCount==0,"partial search not cached");
  Check(Q(g,0,2,1)==Verdict.Impossible,"full negative search");
  long before=g.Searches;Check(Q(g,0,2,1)==Verdict.Impossible&&g.Searches==before,"negative cache reuse");
  var rng=new Random(20261213);int comparisons=0;
  for(int k=0;k<250;k++){
   int n=rng.Next(3,35);edges=new List<Arc>();
   for(int i=0;i<n*4;i++)edges.Add(new Arc(rng.Next(n),rng.Next(n),(ulong)rng.Next(4)));
   g=new TransportGraph(n,edges);
   for(int i=0;i<100;i++){int s=rng.Next(n),t=rng.Next(n);ulong p=(ulong)rng.Next(4);
    bool expected=Ref(n,edges,s,t,p);var actual=Q(g,s,t,p);
    if(actual!=(expected?Verdict.Possible:Verdict.Impossible))throw new Exception("random mismatch "+k+" "+s+" "+t+" "+p);
    comparisons++;}
  }
  Check(comparisons==25000,"25000 random directed graph reference comparisons");
  // Three bidirectional rooms with two controlled doors, 100000 cells.
  int size=100000;edges=new List<Arc>(size*2);
  for(int i=0;i<size-1;i++){ulong mask=(i==33332?1UL:i==66665?2UL:0UL);Pair(edges,i,i+1,mask,mask);}
  var timer=Stopwatch.StartNew();g=new TransportGraph(size,edges);timer.Stop();
  Console.WriteLine("BENCH build_ms="+timer.ElapsedMilliseconds+" cells="+size+" edges="+edges.Count+" components="+g.ComponentCount);
  Check(g.ComponentCount==3,"100k graph compresses to 3 regions");
  timer.Restart();int blocked=0;
  for(int i=0;i<100000;i++)if(Q(g,i%33333,99999,3)==Verdict.Impossible)blocked++;
  timer.Stop();Check(blocked==100000,"100000 repeated negative transport queries");
  Console.WriteLine("BENCH cached_100k_ms="+timer.ElapsedMilliseconds+" full_searches="+g.Searches+" cache_entries="+g.CacheCount);
  Console.WriteLine("ALL "+tests+" ASSERTIONS PASSED");
 }
}
