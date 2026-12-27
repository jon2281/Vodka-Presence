using System;
using System.Runtime.InteropServices;

internal sealed class Idle {
    [StructLayout(LayoutKind.Sequential)]
    struct LastInput { internal uint Size,Tick; }
    [StructLayout(LayoutKind.Sequential)]
    struct Pad {
        internal uint Packet;
        internal ushort Buttons;
        internal byte Left,Right;
        internal short LX,LY,RX,RY;
    }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput info);
    [DllImport("xinput1_4.dll")] static extern uint XInputGetState(uint index,out Pad state);
    const uint Threshold=300000;
    ulong since=Signal.GetTickCount64();
    readonly uint?[] packets=new uint?[4];
    // Only keep an inactivity timestamp and packet counters. Never record the input.
    internal bool Observe(ulong now,uint desktopAge,bool controller){
        if(controller || now<since)since=now;
        return now-since>=Threshold && desktopAge>=Threshold;
    }
    bool Controller(){
        bool active=false;
        for(uint index=0;index<4;index++){
            Pad p;
            if(XInputGetState(index,out p)!=0){packets[index]=null;continue;}
            if(packets[index]!=p.Packet || p.Buttons!=0 || p.Left>30 || p.Right>30 ||
                Math.Abs((int)p.LX)>7849 || Math.Abs((int)p.LY)>7849 ||
                Math.Abs((int)p.RX)>8689 || Math.Abs((int)p.RY)>8689)active=true;
            packets[index]=p.Packet;
        }
        if(active)return true;
        foreach(var pad in Windows.Gaming.Input.Gamepad.Gamepads){
            var state=pad.GetCurrentReading();
            if((uint)state.Buttons!=0 || state.LeftTrigger>0.12 || state.RightTrigger>0.12 ||
                Math.Abs(state.LeftThumbstickX)>0.24 || Math.Abs(state.LeftThumbstickY)>0.24 ||
                Math.Abs(state.RightThumbstickX)>0.27 || Math.Abs(state.RightThumbstickY)>0.27)return true;
        }
        return false;
    }
    internal bool Check(bool enabled){
        ulong now=Signal.GetTickCount64();
        if(!enabled){since=now;return false;}
        try{
            LastInput input=new LastInput{Size=(uint)Marshal.SizeOf(typeof(LastInput))};
            if(GetLastInputInfo(ref input)){
                uint age=unchecked((uint)now-input.Tick);
                return Observe(now,age,age>=5000 && Controller());
            }
        }catch(Exception){ /* Unknown input state should never mark the player away. */ }
        since=now;return false;
    }
}
