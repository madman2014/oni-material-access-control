using System;
using MaterialAccessControl;
class RetryTests {
 static int n;
 static void Check(bool b,string name){if(!b)throw new Exception("FAIL "+name);n++;Console.WriteLine("PASS "+name);}
 static void Main(){
  var p=new RetryPolicy(4);var a=new RouteKey(50184,119700,42,24,1);
  Check(!p.Blocked(a,100),"unseen route allowed");
  Check(p.Fail(a,100,false)==0&&!p.Blocked(a,100),"ordinary failure no restriction");
  Check(p.Fail(new RouteKey(50184,119700,42,24,0),100,true)==0,"compliant cargo no restriction");
  Check(p.Fail(a,100,true)==15000&&p.Blocked(a,100),"first evidenced failure 15s");
  Check(p.Blocked(a,15099)&&!p.Blocked(a,15100),"exact expiry");
  Check(!p.Blocked(new RouteKey(50185,119700,42,24,1),1000),"alternative source allowed");
  Check(!p.Blocked(new RouteKey(50184,119701,42,24,1),1000),"alternative destination allowed");
  Check(!p.Blocked(new RouteKey(119700,50184,42,24,1),1000),"reverse route independent");
  Check(!p.Blocked(new RouteKey(50184,119700,43,24,1),1000),"other material allowed");
  Check(!p.Blocked(new RouteKey(50184,119700,42,24,2),1000),"changed cargo profile allowed");
  Check(!p.Blocked(new RouteKey(50184,119700,42,25,1),1000),"rule change invalidates");
  Check(p.Fail(a,200,true)==14900&&!p.Blocked(a,15100),"concurrent failures do not extend first cooldown");
  Check(p.Fail(a,15100,true)==60000,"second 60s");
  Check(p.Fail(a,75100,true)==180000,"third 180s");
  Check(p.Fail(a,255100,true)==300000,"fourth 300s");
  Check(p.Fail(a,555100,true)==300000,"delay capped");
  Check(p.Fail(a,1035101,true)==15000,"old streak resets after expiry and inactivity");
  p.Success(a);Check(!p.Blocked(a,1035102)&&p.Fail(a,1035103,true)==15000,"successful route clears streak");
  for(int i=1;i<=4;i++)p.Fail(new RouteKey(i,2,42,24,1),1035103+i,true);
  Check(p.Count==4&&!p.Blocked(a,1035110),"bounded memory evicts oldest");
  p.Clear();Check(p.Count==0,"session reset");
  Check(RetryPolicy.MatchesEnd(false,false,0,123,24,24),"native cleanup null-driver failure matches recorded attempt");
  Check(!RetryPolicy.MatchesEnd(true,false,0,123,24,24),"missing driver cannot confirm success");
  Check(!RetryPolicy.MatchesEnd(false,true,456,123,24,24),"different driver rejected");
  Check(!RetryPolicy.MatchesEnd(false,false,0,123,24,25),"stale cleanup after rule change rejected");
  Check(RetryPolicy.MatchesEnd(true,true,123,123,24,24),"normal success matches");
  var route=new RouteKey(50151,119700,42,26,1);
  Check(RetryPolicy.MatchesEnd(false,false,0,123,26,26)&&p.Fail(route,600000,true)==15000&&p.Blocked(route,600001),"real failed route callback to candidate rejection");
  Console.WriteLine("PASS TOTAL "+n);
 }
}
