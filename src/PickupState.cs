namespace MaterialAccessControl {
 internal static class PickupState {
  internal const int Stride=512, Modes=16, Flags=32;
  internal static int Encode(int cell,int mode,int flags){return cell*Stride+mode*Flags+flags;}
  internal static int Cell(int state){return state/Stride;}
  internal static int Mode(int state){return (state%Stride)/Flags;}
  internal static int Equipment(int state){return state%Flags;}
 }
}
