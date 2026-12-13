using System;
using System.Collections.Concurrent;
namespace MaterialAccessControl {
 // For material transfers, direction is the item's motion, not the worker's
 // facing or the direction of the worker's approach. Unlike movement, no
 // "already inside the door may escape" exemption for moving a loose item.
 internal static class TransferPolicy {
  internal static bool Deny(ConcurrentDictionary<int,Rule> rules,Cargo cargo,int source,int dest,int width){
   if(cargo==null||!cargo.carrying||width<=0||source<0||dest<0)return false;
   if(source==dest){Rule inside;return rules.TryGetValue(source,out inside)&&Policy.Reject(inside.mask,cargo.carrying,cargo.volatileCargo,cargo.hasTemperature,cargo.low,cargo.high,inside.min,inside.max);}
   int sx=source%width,sy=source/width,dx=dest%width-sx,dy=dest/width-sy;
   // Only local interactions. For long distance operations no unsupported claim.
   if(Math.Max(Math.Abs(dx),Math.Abs(dy))>8)return false;
   int minX=Math.Min(sx,sx+dx),maxX=Math.Max(sx,sx+dx);
   int minY=Math.Min(sy,sy+dy),maxY=Math.Max(sy,sy+dy);
   for(int y=minY;y<=maxY+1;y++)for(int x=minX;x<=maxX;x++){
    Rule r;if(!rules.TryGetValue(y*width+x,out r))continue;
    int along=r.verticalPassage?dy:dx;
    if(!r.Reject(cargo,dx,dy)||along==0)continue;
    // Door plane is a tile-width strip. Test the transfer segment's projection
    // at the door cell center (clamped for endpoints in the doorway).
    int plane=r.verticalPassage?y:x;
    int a=r.verticalPassage?sy:sx,b=a+along;
    if(plane<Math.Min(a,b)||plane>Math.Max(a,b))continue;
    double t=(plane-a)/(double)along;
    double cross=r.verticalPassage?sx+t*dx:sy+t*dy;
    int perpendicular=r.verticalPassage?x:y;
    // Include the head/hand height for upright doors, as native movement does.
    if(Math.Abs(cross-perpendicular)<=0.500001 ||
       (!r.verticalPassage && Math.Abs(cross+1-perpendicular)<=0.500001))return true;
   }
   return false;
  }
 }
}
