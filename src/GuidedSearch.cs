using System;
using System.Collections.Generic;
namespace MaterialGraphResearch {
 // Heuristic determines ordering only; never prunes. Exhaustion proves reachability
 // in the supplied graph. No negative cache or retained world state.
 internal static class GuidedSearch {
  struct Entry {internal int Cell,Score;internal Entry(int c,int s){Cell=c;Score=s;}}
  sealed class Frontier {
   readonly List<Entry> heap=new List<Entry>();
   readonly Func<int,int> priority;
   internal Frontier(Func<int,int> p){priority=p;}
   internal int Count{get{return heap.Count;}}
   internal void Add(int cell){
    var e=new Entry(cell,priority(cell));int i=heap.Count;heap.Add(e);
    while(i>0){int p=(i-1)/2;if(heap[p].Score<=e.Score)break;heap[i]=heap[p];i=p;}
    heap[i]=e;
   }
   internal int Pop(){
    int result=heap[0].Cell;int last=heap.Count-1;var e=heap[last];heap.RemoveAt(last);
    if(last>0){int i=0;while(i*2+1<last){int j=i*2+1;if(j+1<last&&heap[j+1].Score<heap[j].Score)j++;if(e.Score<=heap[j].Score)break;heap[i]=heap[j];i=j;}heap[i]=e;}
    return result;
   }
  }
  internal delegate bool Expand(int cell,bool filtered,List<int> allowed,List<int> rejected);
  internal sealed class Result {
   internal Verdict Verdict=Verdict.Unknown;
   internal string Reason="endpoints";
   internal int Visited,FilteredVisited,Blocked,Boundary;
  }
  internal static Result Compare(int[] sources,int[] targets,int limit,Func<int,int> priority,
   Expand expand,Func<bool> expired,Func<bool> baselineAllowed){
   var r=new Result();
   if(sources==null||targets==null||sources.Length==0||targets.Length==0||limit<=0)return r;
   var target=new HashSet<int>(targets);var seen=new HashSet<int>();var boundary=new HashSet<int>();
   var queue=new Frontier(priority);var allowed=new List<int>(64);var rejected=new List<int>(16);
   foreach(int s in sources){
    if(target.Contains(s)){r.Verdict=Verdict.Possible;r.Reason="same_stand_cell";return r;}
    if(seen.Add(s))queue.Add(s);
   }
   bool filtered=true;
   while(true){
    while(queue.Count>0){
     if(r.Visited>=limit||expired()){r.Reason=filtered?"search_budget":"baseline_budget";return r;}
     int v=queue.Pop();r.Visited++;if(filtered)r.FilteredVisited++;
     allowed.Clear();rejected.Clear();
     if(!expand(v,filtered,allowed,rejected)){r.Reason=filtered?"search_incomplete":"baseline_incomplete";return r;}
     foreach(int u in allowed){
      if(target.Contains(u)){r.Verdict=filtered?Verdict.Possible:Verdict.Impossible;r.Reason=filtered?"live_possible":"filter_blocks_live_graph";return r;}
      if(seen.Add(u))queue.Add(u);
     }
     if(filtered)foreach(int u in rejected){r.Blocked++;if(!seen.Contains(u))boundary.Add(u);}
    }
    if(!filtered){r.Reason="baseline_unreachable";return r;}
    // Filtered reachable set fully explored. In the unfiltered graph the only
    // exits from it are previously rejected edges. Start there, never rescan it.
    if(!baselineAllowed()){r.Reason="dirty_negative";return r;}
    filtered=false;
    foreach(int u in boundary)if(seen.Add(u)){
     r.Boundary++;
     if(target.Contains(u)){r.Verdict=Verdict.Impossible;r.Reason="filter_blocks_live_graph";return r;}
     queue.Add(u);
    }
    boundary.Clear();
    if(queue.Count==0){r.Reason="baseline_unreachable";return r;}
   }
  }
 }
}
