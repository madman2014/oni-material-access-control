using System;
using System.Collections.Generic;
using System.Threading;
using HarmonyLib;
using UnityEngine;

namespace MaterialAccessControl {
 internal static class PickupProtection {
  static long standDenials,pickupDenials,deliveryDenials;
  static readonly Cargo probe=new Cargo(true,true,true,float.NegativeInfinity,float.PositiveInfinity);
  internal static void Reset(){standDenials=pickupDenials=deliveryDenials=0;}
  internal static string Stats(){return " stand_denials="+standDenials+" pickup_denials="+pickupDenials+" delivery_denials="+deliveryDenials;}
  internal static Cargo Describe(GameObject obj){
   if(obj==null)return null;
   var pe=obj.GetComponent<PrimaryElement>();
   bool v=obj.GetComponent<Sublimates>()!=null;
   if(pe==null)return new Cargo(true,v,false,0,0);
   v|=Policy.IsVolatileName(pe.ElementID.ToString());
   float t=pe.Temperature-273.15f;
   return new Cargo(true,v,!float.IsNaN(t)&&!float.IsInfinity(t),t,t);
  }
  static bool LocalDeny(Cargo cargo,int from,int to){
   return Grid.IsValidCell(from)&&Grid.IsValidCell(to)&&TransferPolicy.Deny(Runtime.Rules,cargo,from,to,Grid.WidthInCells);
  }
  internal static void FilterStands(Navigator nav,int targetCell,ref IReadOnlyList<CellOffset> offsets){
   if(!Runtime.Active||!Diagnostic.OnMain||nav==null||offsets==null||offsets.Count==0)return;
   CargoTracker tracker;if(!Runtime.ByNavigator.TryGetValue(nav,out tracker))return;
   var target=nav.target;
   var item=target as Pickupable;
   if(item==null&&target!=null)item=target.GetComponent<Pickupable>();
   var storage=target as Storage;
   // Only physical pickup/delivery targets. Do not filter general work.
   if(item==null&&storage==null)return;
   Cargo c=null;List<CellOffset> allowed=null;
   for(int i=0;i<offsets.Count;i++){
    var o=offsets[i];int stand=Grid.OffsetCell(targetCell,o);
    bool pick=item!=null;int from=pick?targetCell:stand,to=pick?stand:targetCell;
    bool denied=false;
    if(LocalDeny(probe,from,to)){
     if(c==null)c=pick?Describe(item.gameObject):tracker.ReadCargo();
     denied=LocalDeny(c,from,to);
    }
    if(denied){
     if(allowed==null){allowed=new List<CellOffset>();for(int k=0;k<i;k++)allowed.Add(offsets[k]);}
     long n=++standDenials;if(n<=20||n%100==0)Debug.Log("[MAC-TRANSFER] STAND_BLOCK nav="+nav.GetInstanceID()+" kind="+(pick?"pickup":"delivery")+" from="+from+" to="+to+" count="+n+" version="+Diagnostic.Version);
    }else if(allowed!=null)allowed.Add(o);
   }
   if(allowed!=null)offsets=allowed;
  }
  static Func<Pickupable,FetchChore,bool> matches;
  internal static bool BeforeDelivery(FetchAreaChore.StatesInstance smi,Chore.Precondition.Context context,List<Pickupable> items){
   if(!Runtime.Active||!Diagnostic.OnMain||context.consumerState==null||items==null||smi.deliveries.Count==0)return true;
   var nav=context.consumerState.navigator;
   if(nav==null||!Runtime.ByNavigator.ContainsKey(nav))return true;
   var delivery=smi.deliveries[0];var dest=delivery.destination;var chore=delivery.chore;
   if(dest==null||chore==null)return true;
   int from=Grid.PosToCell(nav),to=Grid.PosToCell(dest);
   if(!LocalDeny(probe,from,to))return true;
   if(matches==null)matches=(Func<Pickupable,FetchChore,bool>)Delegate.CreateDelegate(typeof(Func<Pickupable,FetchChore,bool>),AccessTools.Method(typeof(FetchAreaChore),"IsPickupableStillValidForChore"));
   float remaining=delivery.amount;
   foreach(var item in items){
    if(remaining<=0)break;
    if(item==null||!matches(item,chore))continue;
    float mass=item.FetchTotalAmount;if(mass<=0)continue;
    if(LocalDeny(Describe(item.gameObject),from,to)){
     RetryFeedback.Note(nav);long n=++deliveryDenials;
     if(n<=20||n%100==0)Debug.Log("[MAC-TRANSFER] DELIVERY_BLOCK nav="+nav.GetInstanceID()+" item="+item.GetInstanceID()+" from="+from+" to="+to+" count="+n+" version="+Diagnostic.Version);
     try{smi.DeliverFail();}catch(Exception e){Enforcement.Error(e);}
     return false;
    }
    remaining-=mass;
   }
   return true;
  }
  internal static bool BeforePickup(Pickupable item,WorkerBase worker){
   if(!Runtime.Active||!Diagnostic.OnMain||Runtime.Rules.IsEmpty||item==null||worker==null)return true;
   var nav=worker.GetComponent<Navigator>();
   if(nav==null||!Runtime.ByNavigator.ContainsKey(nav))return true;
   int from=Grid.PosToCell(item),to=Grid.PosToCell(worker);
   var cargo=Describe(item.gameObject);
   bool local=LocalDeny(probe,from,to)&&LocalDeny(cargo,from,to);
   // The original OnCompleteWork calls setResultCb(null) when Take fails.
   // Use the same result callback; do not split/consume or move the item.
   var info=worker.GetStartWorkInfo() as Pickupable.PickupableStartWorkInfo;
   if(info==null||info.setResultCb==null)return true;
   if(!local&&!PickupRouteCheck.Deny(nav,item,cargo))return true;
   if(local){
   RetryFeedback.Note(nav);long n=++pickupDenials;
   if(n<=20||n%100==0)Debug.Log("[MAC-TRANSFER] PICKUP_BLOCK nav="+nav.GetInstanceID()+" item="+item.GetInstanceID()+" from="+from+" to="+to+" count="+n+" version="+Diagnostic.Version);
   }
   try{info.setResultCb(null);}catch(Exception e){Enforcement.Error(e);}
   return false;
  }
 }
 [HarmonyPatch(typeof(NavTactic),"GetCellPreferences")]
 internal static class TransferStandPatch {
  static void Prefix(int __0,ref IReadOnlyList<CellOffset> __1,Navigator __2){
   try{PickupProtection.FilterStands(__2,__0,ref __1);}catch(Exception e){Enforcement.Error(e);}
  }
 }
 [HarmonyPatch(typeof(Pickupable),"OnCompleteWork")]
 internal static class PickupCompletionPatch {
  static bool Prefix(Pickupable __instance,WorkerBase __0){
   try{return PickupProtection.BeforePickup(__instance,__0);}catch(Exception e){Enforcement.Error(e);return true;}
  }
 }
 [HarmonyPatch(typeof(FetchAreaChore.StatesInstance),"DeliverComplete")]
 internal static class DeliveryCompletionPatch {
  static bool Prefix(FetchAreaChore.StatesInstance __instance,Chore.Precondition.Context ___rootContext,List<Pickupable> ___deliverables){
   try{return PickupProtection.BeforeDelivery(__instance,___rootContext,___deliverables);}catch(Exception e){Enforcement.Error(e);return true;}
  }
 }
}
