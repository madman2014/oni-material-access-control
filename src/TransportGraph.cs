using System;
using System.Collections.Generic;
namespace MaterialGraphResearch {
 public enum Verdict { Unknown, Possible, Impossible }
 public struct Arc {
  public readonly int From,To;
  public readonly ulong Blockers;
  public Arc(int from,int to,ulong blockers=0){From=from;To=to;Blockers=blockers;}
 }
 // Exact SCC contraction of unconditional directed arcs; no undirected merging.
 // NavType projection, if used by caller, is an intentional over-approximation.
 public sealed class TransportGraph {
  readonly int[] component;
  readonly List<Arc>[] incoming;
  readonly int maxCache;
  readonly Dictionary<System.Tuple<ulong,int>,bool[]> cache=new Dictionary<System.Tuple<ulong,int>,bool[]>();
  public int ComponentCount {get {return incoming.Length;}}
  public int CacheCount {get {return cache.Count;}}
  public long Searches {get;private set;}
  public TransportGraph(int n,IList<Arc> edges,int cacheLimit=32) {
   if(n<=0||cacheLimit<0)throw new ArgumentOutOfRangeException();
   maxCache=cacheLimit;
   var f=new List<int>[n]; var r=new List<int>[n];
   foreach(var e in edges) {
    if(e.From<0||e.To<0||e.From>=n||e.To>=n)throw new ArgumentException("Invalid endpoint");
    if(e.Blockers!=0)continue;
    if(f[e.From]==null)f[e.From]=new List<int>();
    if(r[e.To]==null)r[e.To]=new List<int>();
    f[e.From].Add(e.To);r[e.To].Add(e.From);
   }
   var seen=new bool[n];var order=new List<int>(n);
   var stack=new int[n];var next=new int[n];
   for(int i=0;i<n;i++) {
    if(seen[i])continue;
    int top=0;stack[0]=i;next[0]=0;seen[i]=true;
    while(top>=0) {
     int v=stack[top];
     if(f[v]!=null&&next[top]<f[v].Count) {
      int u=f[v][next[top]++];
      if(!seen[u]){seen[u]=true;stack[++top]=u;next[top]=0;}
     }else{order.Add(v);top--;}
    }
   }
   component=new int[n];for(int i=0;i<n;i++)component[i]=-1;
   int count=0;
   for(int i=order.Count-1;i>=0;i--) {
    int v=order[i];if(component[v]>=0)continue;
    int top=0;stack[0]=v;component[v]=count;
    while(top>=0){
     int u=stack[top--];if(r[u]==null)continue;
     foreach(int t in r[u])if(component[t]<0){component[t]=count;stack[++top]=t;}
    }
    count++;
   }
   incoming=new List<Arc>[count];
   var distinct=new HashSet<System.Tuple<int,int,ulong>>();
   foreach(var e in edges) {
    int a=component[e.From], b=component[e.To];
    if(a==b||!distinct.Add(System.Tuple.Create(a,b,e.Blockers)))continue;
    if(incoming[b]==null)incoming[b]=new List<Arc>();
    incoming[b].Add(new Arc(a,b,e.Blockers));
   }
  }
  public int Region(int v){return v<0||v>=component.Length?-1:component[v];}
  // No cache entry is written until a complete search has proved reachability.
  public Verdict Query(IList<int> sources,IList<int> destinations,ulong profile,int budget=1000000) {
   if(sources==null||destinations==null||sources.Count==0||destinations.Count==0||budget<0)return Verdict.Unknown;
   foreach(int v in sources)if(Region(v)<0)return Verdict.Unknown;
   foreach(int v in destinations)if(Region(v)<0)return Verdict.Unknown;
   bool unknown=false;
   var targets=new HashSet<int>();
   foreach(int t in destinations)targets.Add(Region(t));
   foreach(int target in targets){
    foreach(int s in sources)if(Region(s)==target)return Verdict.Possible;
    var key=System.Tuple.Create(profile,target);
    bool[] reach;
    if(!cache.TryGetValue(key,out reach)){
     Searches++;reach=new bool[incoming.Length];reach[target]=true;
     var queue=new Queue<int>();queue.Enqueue(target);bool complete=true;
     while(queue.Count>0){
      int v=queue.Dequeue();if(incoming[v]==null)continue;
      foreach(var e in incoming[v]){
       if(budget--<=0){complete=false;break;}
       if((e.Blockers&profile)!=0||reach[e.From])continue;
       reach[e.From]=true;queue.Enqueue(e.From);
      }
      if(!complete)break;
     }
     foreach(int s in sources)if(reach[Region(s)])return Verdict.Possible;
     if(!complete){unknown=true;continue;}
     if(maxCache>0){if(cache.Count>=maxCache)cache.Clear();cache[key]=reach;}
     foreach(int s in sources)if(reach[Region(s)])return Verdict.Possible;
    }else foreach(int s in sources)if(reach[Region(s)])return Verdict.Possible;
   }
   return unknown?Verdict.Unknown:Verdict.Impossible;
  }
 }
}
