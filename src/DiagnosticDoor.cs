using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using HarmonyLib;
using KSerialization;
using UnityEngine;

namespace MaterialAccessControl {
 public sealed class Mod : KMod.UserMod2 {
  public override void OnLoad(Harmony harmony) {
   base.OnLoad(harmony);
   Debug.Log("[MaterialAccessControl] v0.2.2-enforcement loaded; ACTIVE cargo passage and local pickup filters; task preflight and retry feedback enabled");
  }
 }
 // Main simulation thread publishes; navigation workers only read immutable data.
 internal static class Runtime {
  internal static readonly ConcurrentDictionary<int,Rule> Rules=new ConcurrentDictionary<int,Rule>();
  internal static readonly ConcurrentDictionary<int,Cargo> Loads=new ConcurrentDictionary<int,Cargo>();
  internal static readonly HashSet<CargoTracker> Trackers=new HashSet<CargoTracker>();
  internal static readonly Dictionary<Navigator,CargoTracker> ByNavigator=new Dictionary<Navigator,CargoTracker>();
  internal static volatile bool Active;
  internal static void RefreshAll() {
   foreach(CargoTracker t in Trackers) if(t!=null) t.RefreshCargo();
  }
 }
 [HarmonyPatch(typeof(DoorConfig),"DoPostConfigureComplete")]
 internal static class DoorPatch {
  static void Postfix(GameObject go) {go.AddOrGet<MaterialFilter>();}
 }
 [HarmonyPatch(typeof(BaseMinionConfig),"BaseMinion")]
 internal static class MinionPatch {
  static void Postfix(GameObject __result) {if(__result!=null) __result.AddOrGet<CargoTracker>();}
 }
 public sealed class CargoTracker : KMonoBehaviour,ISim200ms {
  private Navigator navigator;
  private Storage storage;
  private MinionIdentity identity; private int proxy=-1,storageSubscription=-1;
  private int moveId,moveFrom,moveTo,moveVersion;
  protected override void OnSpawn() {
   base.OnSpawn();
   navigator=GetComponent<Navigator>(); storage=GetComponent<Storage>(); identity=GetComponent<MinionIdentity>();
   Runtime.Trackers.Add(this);
   if(navigator!=null)Runtime.ByNavigator[navigator]=this;
   storageSubscription=Subscribe((int)GameHashes.OnStorageChange,OnStorageChanged);
   if(Runtime.Active)RefreshCargo();
   Diagnostic.Invalidate();
  }
  public void Sim200ms(float dt){if(Runtime.Active){RefreshCargo();Preflight.Pump();}if(moveId!=0&&MovementTrace.Enabled&&navigator!=null)ObservePosition(Grid.PosToCell(navigator),false);}
  private void OnStorageChanged(object data){if(Runtime.Active)RefreshCargo();}
  internal void RefreshCargo(){
   if(!Diagnostic.OnMain||storage==null||identity==null||identity.assignableProxy==null)return;
   var p=identity.assignableProxy.Get();if(p==null)return;
   var id=p.GetComponent<KPrefabID>();if(id==null)return;
   Cargo old;if(proxy!=id.InstanceID){if(proxy!=-1)Runtime.Loads.TryRemove(proxy,out old);proxy=id.InstanceID;}
   var c=ReadCargo();
   if(c==null||!c.carrying){Runtime.Loads.TryRemove(proxy,out old);return;}
   if(Runtime.Loads.TryGetValue(proxy,out old)&&old.volatileCargo==c.volatileCargo&&old.hasTemperature==c.hasTemperature&&old.low==c.low&&old.high==c.high)return;
   Runtime.Loads[proxy]=c;
  }
  internal Cargo ReadCargo(){
   if(storage==null)return null;
   bool carrying=false,v=false,t=false;float low=float.PositiveInfinity,high=float.NegativeInfinity;
   foreach(var item in storage.items){
    if(item==null)continue;carrying=true;
    if(item.GetComponent<Sublimates>()!=null)v=true;
    var pe=item.GetComponent<PrimaryElement>();if(pe==null)continue;
    v|=Policy.IsVolatileName(pe.ElementID.ToString());
    float temp=pe.Temperature-273.15f;
    if(float.IsNaN(temp)||float.IsInfinity(temp))continue;
    t=true;low=Math.Min(low,temp);high=Math.Max(high,temp);
   }
   return new Cargo(carrying,v,t,low,high);
  }
  internal void RecordMove(int id,int a,int b,int version){moveId=id;moveFrom=a;moveTo=b;moveVersion=version;}
  internal void ObservePosition(int cell,bool next){
   if(moveId==0)return;
   if(cell==moveTo||next){
    if(MovementTrace.PermitLog())Debug.Log("[MAC-DIAG] MOVE_END seq="+moveId+" from="+moveFrom+" expected="+moveTo+" actual="+cell+" reached="+(cell==moveTo)+" version="+moveVersion+" current_version="+Diagnostic.Version);
    moveId=0;
   }
  }
  protected override void OnCleanUp() {
   if(storageSubscription!=-1)Unsubscribe(ref storageSubscription);
   Cargo old;if(proxy!=-1){Runtime.Loads.TryRemove(proxy,out old);RetryFeedback.Forget(proxy);}
   Runtime.Trackers.Remove(this);
   if(!ReferenceEquals(navigator,null))Runtime.ByNavigator.Remove(navigator);
   Diagnostic.Invalidate();
   base.OnCleanUp();
  }
 }
 [SerializationConfig(MemberSerialization.OptIn)]
 public sealed class MaterialFilter : KMonoBehaviour {
  [Serialize] private int mask=0;
  [Serialize] private int direction=Policy.Both;
  [Serialize] private float min=5f;
  [Serialize] private float max=80f;
  [Serialize] private int step=10;
  private int[] cells;
  private int menuSubscription=-1, copySubscription=-1;
  private bool verticalPassage;
  protected override void OnSpawn() {
   base.OnSpawn();
   Building building=GetComponent<Building>();
   if(building==null) return;
   cells=(int[])building.PlacementCells.Clone();
   verticalPassage=cells.Length>1 && cells[0]/Grid.WidthInCells==cells[1]/Grid.WidthInCells;
   min=Policy.Clamp(min,-273,2000); max=Policy.Clamp(max,min,2000);
   if(step!=1 && step!=10 && step!=100) step=10;
   mask&=3;
   if(direction<0 || direction>2) direction=0;
   menuSubscription=Subscribe((int)GameHashes.RefreshUserMenu,Menu);
   copySubscription=Subscribe((int)GameHashes.CopySettings,Copy);
   Publish();
  }
  private void Copy(object data) {
   GameObject source=data as GameObject;
   MaterialFilter other=source==null?null:source.GetComponent<MaterialFilter>();
   if(other==null) return;
   mask=other.mask; direction=other.direction; min=other.min; max=other.max; step=other.step;
   Changed();
  }
  private void Publish() {
   if(cells==null) return;
   bool hadRule=Runtime.Rules.ContainsKey(cells[0]);
   if(mask!=0||hadRule)Diagnostic.RuleChanged(mask,direction,min,max,cells);
   if(mask==0) {
    for(int i=0;i<cells.Length;i++) {Rule old;Runtime.Rules.TryRemove(cells[i],out old);}
    Runtime.Active=!Runtime.Rules.IsEmpty;
    if(!Runtime.Active) Runtime.Loads.Clear();
    return;
   }
   Rule rule=new Rule(mask,direction,min,max,cells,Grid.WidthInCells);
   bool wasActive=Runtime.Active;
   for(int i=0;i<cells.Length;i++) Runtime.Rules[cells[i]]=rule;
   Runtime.Active=true;
   if(!wasActive) Runtime.RefreshAll();
  }
  private void Changed() {Publish(); if(Game.Instance!=null) Game.Instance.userMenu.Refresh(gameObject);}
  private void Button(string title,System.Action click,string tip) {
   Game.Instance.userMenu.AddButton(gameObject,new KIconButtonMenu.ButtonInfo("action_building_disabled",title,click,tooltipText:tip),1.1f);
  }
  private void Menu(object data) {
   Button("ACTIVE - passage filter",()=>{},"Active passage, local transfer and task preflight protection. Turn both filters off to disable.");
   Button("挥发物过滤: "+((mask&1)!=0?"开":"关"),()=>{mask^=1;Changed();},"阻止携带有原版挥发组件或已知挥发性元素的小人通行。");
   Button("温度过滤: "+((mask&2)!=0?"开":"关"),()=>{mask^=2;Changed();},"任意搬运物品低于下限或高于上限时禁止通行；空手不受影响。");
   if(mask==0) return;
   string dir=direction==0?"双向":direction==1?(verticalPassage?"向下":"向左"):(verticalPassage?"向上":"向右");
   Button("禁止通行方向: "+dir,()=>{direction=(direction+1)%3;Changed();},"限制小人实际移动方向；原版门禁仍有效。");
   if((mask&2)==0) return;
   Button("最低温 "+min.ToString("0")+" °C  -"+step,()=>{min=Policy.Clamp(min-step,-273,max);Changed();},"降低允许温度下限。");
   Button("最低温 "+min.ToString("0")+" °C  +"+step,()=>{min=Policy.Clamp(min+step,-273,max);Changed();},"提高允许温度下限。");
   Button("最高温 "+max.ToString("0")+" °C  -"+step,()=>{max=Policy.Clamp(max-step,min,2000);Changed();},"降低允许温度上限。");
   Button("最高温 "+max.ToString("0")+" °C  +"+step,()=>{max=Policy.Clamp(max+step,min,2000);Changed();},"提高允许温度上限。");
   Button("调温步长: "+step+" °C",()=>{step=step==1?10:step==10?100:1;Changed();},"切换 1、10、100 摄氏度步长。");
  }
  protected override void OnCleanUp() {
   mask=0;Publish();
   if(menuSubscription!=-1) Unsubscribe(ref menuSubscription);
   if(copySubscription!=-1) Unsubscribe(ref copySubscription);
   base.OnCleanUp();
  }
 }
}
