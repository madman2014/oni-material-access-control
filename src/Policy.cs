using System;
using System.Collections.Concurrent;
namespace MaterialAccessControl {
 public static class Policy {
  public const int Volatile=1, Temperature=2;
  public const int Both=0, Left=1, Right=2;
  public static bool IsVolatileName(string name) {
   return name=="SlimeMold" || name=="ToxicSand" || name=="OxyRock" || name=="BleachStone" || name=="DirtyWater";
  }
  public static bool Reject(int mask,bool carrying,bool volatileCargo,bool hasTemperature,float low,float high,float min,float max) {
   if(!carrying) return false;
   return ((mask&Volatile)!=0 && volatileCargo) ||
    ((mask&Temperature)!=0 && hasTemperature && (low<min || high>max));
  }
  public static bool RestrictsDirection(int direction,int delta) {
   if(delta==0) return false;
   return direction==Both || (direction==Left && delta<0) || (direction==Right && delta>0);
  }
  public static float Clamp(float x,float lo,float hi) { return Math.Max(lo,Math.Min(hi,x)); }
 }
 internal sealed class Cargo {
  internal readonly bool carrying, volatileCargo, hasTemperature;
  internal readonly float low, high;
  internal Cargo(bool c,bool v,bool t,float l,float h) {carrying=c;volatileCargo=v;hasTemperature=t;low=l;high=h;}
 }
 internal sealed class Rule {
  internal readonly int mask,direction;
  internal readonly float min,max;
  internal readonly int[] cells;
  internal readonly bool verticalPassage;
  internal Rule(int m,int d,float l,float h,int[] c,int width) {
   mask=m;direction=d;min=l;max=h;cells=c;
   verticalPassage=c.Length>1 && c[0]/width==c[1]/width;
  }
  internal bool Reject(Cargo c,int dx,int dy) {
   return Policy.RestrictsDirection(direction,verticalPassage?dy:dx) &&
    Policy.Reject(mask,c.carrying,c.volatileCargo,c.hasTemperature,c.low,c.high,min,max);
  }
  internal bool Contains(int cell,int width) {
   for(int i=0;i<cells.Length;i++)
    if(cells[i]==cell || (!verticalPassage && cells[i]==cell+width)) return true;
   return false;
  }
 }
 internal static class RoutePolicy {
  internal static bool DenyAt(ConcurrentDictionary<int,Rule> rules,Cargo c,int source,int cell,int dx,int dy,int width) {
   Rule r;
   if(!rules.TryGetValue(cell,out r) || r.Contains(source,width)) return false;
   int along=r.verticalPassage?dy:dx;
   int relative=r.verticalPassage?cell/width-source/width:cell%width-source%width;
   if(along==0 || relative*along<=0) return false;
   return r.Reject(c,dx,dy);
  }
  internal static bool DenySegment(ConcurrentDictionary<int,Rule> rules,Cargo c,int source,int dest,int width) {
   if(c==null || !c.carrying || width<=0 || source<0 || dest<0) return false;
   int sx=source%width, sy=source/width, dx=dest%width-sx, dy=dest/width-sy;
   int count=Math.Max(Math.Abs(dx),Math.Abs(dy));
   // Long-range transport is not a physical door traversal.
   if(count==0 || count>8) return false;
   for(int k=1;k<=count;k++) {
    int x=sx+dx*k/count, y=sy+dy*k/count, cell=y*width+x;
    if(DenyAt(rules,c,source,cell,dx,dy,width)) return true;
    if(DenyAt(rules,c,source,cell+width,dx,dy,width)) return true;
   }
   return false;
  }
 }
}
