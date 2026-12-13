using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using MaterialAccessControl;
using MaterialGraphResearch;
class PreflightTests {
 static int n;
 static void Check(bool b,string msg){if(!b)throw new Exception("FAIL "+msg);n++;Console.WriteLine("PASS "+msg);}
 static void Main(){
  var rules=new ConcurrentDictionary<int,Rule>();int w=1160,g=119707;int[] cells={g,g+w};
  foreach(int c in cells)rules[c]=new Rule(1,0,5,80,cells,w);
  var cargo=new Cargo(true,true,true,7,7);var safe=new Cargo(true,false,true,7,7);
  var pickup=PreflightPolicy.LegalStands(rules,new[]{g-2,g,g+1},g-1,cargo,true,w);
  Check(pickup.Length==1&&pickup[0]==g-2,"pick up only from legal side");
  var delivery=PreflightPolicy.LegalStands(rules,new[]{g-1,g,g+2},g+1,cargo,false,w);
  Check(delivery.Length==1&&delivery[0]==g+2,"deliver only from legal side");
  var reverse=PreflightPolicy.LegalStands(rules,new[]{g-1,g,g+2},g+1,cargo,true,w);
  Check(reverse.Length==1&&reverse[0]==g+2,"reverse pickup");
  var denied=PreflightPolicy.LegalStands(rules,new[]{g,g+1},g-1,cargo,true,w);
  Check(PreflightPolicy.Reject(denied,delivery,Verdict.Unknown),"all pickup stands forbidden");
  Check(PreflightPolicy.Reject(pickup,new int[0],Verdict.Unknown),"all delivery stands forbidden");
  Check(!PreflightPolicy.Reject(null,delivery,Verdict.Unknown),"missing offset data fails open");
  Check(!PreflightPolicy.Reject(pickup,null,Verdict.Impossible),"missing endpoint data fails open");
  Check(!PreflightPolicy.Reject(pickup,delivery,Verdict.Unknown),"timeout or dirty topology fails open");
  Check(!PreflightPolicy.Reject(pickup,delivery,Verdict.Possible),"candidate route allowed");
  Check(PreflightPolicy.Reject(pickup,delivery,Verdict.Impossible),"certified impossibility rejects before pickup");
  Check(PreflightPolicy.LegalStands(rules,new[]{g-2,g,g+1},g-1,safe,true,w).Length==3,"compliant material unaffected");
  rules.Clear();Check(PreflightPolicy.LegalStands(rules,new[]{g-2,g,g+1},g-1,cargo,true,w).Length==3,"disabling filter restores candidates");
  Console.WriteLine("PASS TOTAL "+n);
 }
}
