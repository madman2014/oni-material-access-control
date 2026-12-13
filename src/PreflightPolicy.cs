using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using MaterialGraphResearch;
namespace MaterialAccessControl {
 internal static class PreflightPolicy {
  internal static int[] LegalStands(ConcurrentDictionary<int,Rule> rules,int[] raw,int objectCell,Cargo cargo,bool pickup,int width){
   if(raw==null||raw.Length==0)return null;
   var result=new List<int>(raw.Length);
   foreach(int stand in raw)if(!TransferPolicy.Deny(rules,cargo,pickup?objectCell:stand,pickup?stand:objectCell,width))result.Add(stand);
   return result.ToArray();
  }
  // Empty raw offsets are missing evidence (null). Empty filtered offsets
  // are a local impossibility certificate. Unknown never blocks a candidate.
  internal static bool Reject(int[] starts,int[] ends,Verdict verdict){
   return starts!=null&&ends!=null&&(starts.Length==0||ends.Length==0||verdict==Verdict.Impossible);
  }
 }
}
