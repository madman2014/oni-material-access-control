using System;
using System.Collections.Generic;
namespace MaterialGraphResearch {
 // Pure, bounded directed reachability. No retained world state or negative cache.
 internal static class LiveSearch {
  internal static Verdict Query(int[] sources,int[] destinations,int nodeLimit,
   Func<int,List<int>,bool> expand,Func<bool> timeExpired,out int visited) {
   visited=0;
   if(sources==null||destinations==null||sources.Length==0||destinations.Length==0||nodeLimit<=0)return Verdict.Unknown;
   var target=new HashSet<int>(destinations);
   var seen=new HashSet<int>();
   var queue=new Queue<int>();
   foreach(int s in sources){if(target.Contains(s))return Verdict.Possible;if(seen.Add(s))queue.Enqueue(s);}
   var edges=new List<int>(64);
   while(queue.Count>0){
    if(visited>=nodeLimit||timeExpired())return Verdict.Unknown;
    int v=queue.Dequeue();visited++;
    edges.Clear();
    if(!expand(v,edges))return Verdict.Unknown;
    foreach(int u in edges){
     if(target.Contains(u))return Verdict.Possible;
     if(seen.Add(u))queue.Enqueue(u);
    }
   }
   return Verdict.Impossible;
  }
 }
}
