using System;
using System.Collections.Generic;
using MaterialAccessControl;
namespace MaterialGraphResearch {
 // Compile-only bridge. Caller must supply a stable main-thread snapshot,
 // all relevant duplicant grids, complete endpoint sets and current rules.
 // Do not use this prototype to reject real chores until those contracts are validated.
 internal sealed class GateGeometry {
  readonly List<Rule> gates;
  readonly Dictionary<int,int> cellToGate=new Dictionary<int,int>();
  readonly int width,n;
  internal GateGeometry(int width,int n,IList<Rule> rules) {
   if(width<=0||n<=0||rules.Count>64)throw new ArgumentException("Unsupported graph dimensions or gate count");
   this.width=width;this.n=n;gates=new List<Rule>(rules);
   for(int i=0;i<gates.Count;i++)foreach(int c in gates[i].cells){
    if(c<0||c>=n||cellToGate.ContainsKey(c))throw new ArgumentException("Invalid/overlapping gate");
    cellToGate.Add(c,i);
   }
  }
  internal ulong Profile(Cargo c){
   ulong mask=0;
   for(int i=0;i<gates.Count;i++){
    Rule r=gates[i];
    if(Policy.Reject(r.mask,c.carrying,c.volatileCargo,c.hasTemperature,c.low,c.high,r.min,r.max))mask|=1UL<<i;
   }
   return mask;
  }
  ulong At(int source,int cell,int dx,int dy){
   int i;if(cell<0||cell>=n||!cellToGate.TryGetValue(cell,out i))return 0;
   Rule r=gates[i];if(r.mask==0||r.Contains(source,width))return 0;
   int along=r.verticalPassage?dy:dx;
   int relative=r.verticalPassage?cell/width-source/width:cell%width-source%width;
   return relative*along>0&&Policy.RestrictsDirection(r.direction,along)?1UL<<i:0;
  }
  internal ulong Segment(int source,int dest){
   if(source<0||source>=n||dest<0||dest>=n)return 0;
   int sx=source%width,sy=source/width,dx=dest%width-sx,dy=dest/width-sy;
   int count=Math.Max(Math.Abs(dx),Math.Abs(dy));if(count==0||count>8)return 0;
   ulong bits=0;
   for(int k=1;k<=count;k++){
    int cell=(sy+dy*k/count)*width+sx+dx*k/count;
    bits|=At(source,cell,dx,dy)|At(source,cell+width,dx,dy);
   }
   return bits;
  }
  internal ulong Offset(int source,int dest,int ox,int oy){
   if(source<0||source>=n||dest<0||dest>=n)return 0;
   int sx=source%width,sy=source/width,dx=dest%width-sx,dy=dest/width-sy;
   int count=Math.Max(Math.Abs(dx),Math.Abs(dy));if(count==0||count>8)return 0;
   int x=sx+ox,y=sy+oy;if(x<0||x>=width||y<0)return 0;
   return At(source,y*width+x,dx,dy);
  }
 }
}
