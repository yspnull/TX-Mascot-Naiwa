using System;
using System.IO;
using System.Runtime.InteropServices;
// Run without arguments for a self-contained test. An optional path checks a
// local WAV read-only (22,050 Hz mono 16-bit PCM, 14.12 s +/- 10 ms).
// All playback requests go to Capture, never to a device.
internal static class SoundRegression {
    const int Rate=22050, Samples=Motion.LaughDuration*Rate/1000;
    static int n,plays,stops;
    static IntPtr buffer;
    static void Check(bool ok,string error){n++;if(!ok)throw new Exception(error);}
    // Exercise the signed PCM range with deterministic test data. No recording
    // is needed. The optional odd-length JUNK chunk also tests RIFF padding.
    static short Sample(int i){return unchecked((short)(i*8191+16384));}
    static byte[] Fixture(int samples,bool padding) {
        var data=new byte[44+samples*2+(padding?10:0)];
        using(var w=new BinaryWriter(new MemoryStream(data))) {
            w.Write(0x46464952); w.Write(data.Length-8); w.Write(0x45564157);
            w.Write(0x20746D66); w.Write(16); w.Write((short)1); w.Write((short)1);
            w.Write(Rate); w.Write(2*Rate); w.Write((short)2); w.Write((short)16);
            if(padding){w.Write(0x4B4E554A); w.Write(1); w.Write((short)77);}
            w.Write(0x61746164); w.Write(samples*2);
            for(int i=0;i<samples;i++)w.Write(Sample(i));
        }
        return data;
    }
    static int Expected(int first,int i,int gain) {
        int value=Sample(first+i)*gain/100;
        return i<160?value*i/160:value;
    }
    static bool Capture(IntPtr p, IntPtr module, uint flags){
        if(p==IntPtr.Zero){Check(buffer!=IntPtr.Zero,"double stop");buffer=IntPtr.Zero;stops++;return true;}
        Check(buffer==IntPtr.Zero && flags==7,"playing two samples");
        buffer=p;plays++;
        Check(Marshal.ReadInt32(p,0)==0x46464952 && Marshal.ReadInt32(p,24)==22050,"invalid waveform");
        return true;
    }
    static void ExpectSilent(Stream source) {
        int calls=0;
        using(var s=new LaughAudio(delegate{++calls;return false;},source)){
            Check(!s.Available && s.Wave(0,100)==null,"invalid WAV accepted");
            Check(s.Sync(0,75)&&s.Sync(200,100)&&s.Sync(-1,0),"missing asset raised device error");
        }
        Check(calls==0,"silent mode accessed device");
    }
    static void MissingOrInvalid() {
        ExpectSilent(null);
        ExpectSilent(new MemoryStream());
        ExpectSilent(new MemoryStream(Fixture(0,false)));
        ExpectSilent(new MemoryStream(Fixture(64,false)));
        byte[] b=Fixture(Samples,false);
        foreach(int size in new[]{1,8,11,12,19,40,b.Length-1})
            ExpectSilent(new MemoryStream(b,0,size,false));
        foreach(int offset in new[]{0,4,8,12,20,22,24,28,32,34,36,40}) {
            b[offset]^=1;
            ExpectSilent(new MemoryStream(b,false));
            b[offset]^=1;
        }
    }
    static void ValidateOptional(LaughAudio s) {
        Check(s.Available,"expected 14.12 s (+/- 10 ms), 22050 Hz mono 16-bit PCM WAV");
        byte[] wav=s.Wave(0,100);
        Check(wav!=null && wav.Length>44 && BitConverter.ToInt32(wav,40)==wav.Length-44,
            "invalid converted WAV");
        Check(BitConverter.ToInt32(wav,24)==Rate && BitConverter.ToInt16(wav,22)==1 &&
              BitConverter.ToInt16(wav,34)==16,"incorrect output format");
    }
    static int Main(string[] args){
        if(args.Length>1){Console.Error.WriteLine("Usage: SoundRegression.exe [local.wav]");return 2;}
        MissingOrInvalid();
        // At 22,050 Hz the 10 ms tolerance lies between samples 220 and 221.
        foreach(int direction in new[]{-1,1}) {
            var valid=Fixture(Samples+220*direction,false);
            using(var edge=new LaughAudio(Capture,new MemoryStream(valid,false)))ValidateOptional(edge);
            ExpectSilent(new MemoryStream(Fixture(Samples+221*direction,false),false));
        }
        using(var neighbour=new LaughAudio(Capture)) {
            if(neighbour.Available)ValidateOptional(neighbour);
            else Check(neighbour.Sync(0,45)&&plays==0,"missing resource fallback");
        }
        if(args.Length==1) {
            using(var local=new LaughAudio(Capture,File.OpenRead(args[0])))ValidateOptional(local);
        }
        byte[] fixture=Fixture(Samples,true);
        using(var s=new LaughAudio(Capture,new MemoryStream(fixture,false))) {
            var all=s.Wave(0,100);var normal=s.Wave(0,45);
            Check(s.Available && all!=null && all.Length==44+Samples*2,"unexpected source");
            Check(all.Length-44==BitConverter.ToInt32(all,40),"chunk length");
            Check(s.Wave(0,0)==null && s.Wave(Motion.LaughDuration,100)==null,"mute or end");
            for(int i=0;i<Samples;i++){
                Check(BitConverter.ToInt16(all,44+i*2)==Expected(0,i,100),"PCM round trip");
                Check(BitConverter.ToInt16(normal,44+i*2)==Expected(0,i,45),"volume or ramp");
            }
            for(int i=0;i<Motion.LaughDuration;i+=Motion.LaughStep){
                var skip=s.Wave(i,70);
                int first=i*Rate/1000;
                Check(skip.Length==all.Length-first*2,"seek");
                for(int k=0;k<Samples-first;k+=997)
                    Check(BitConverter.ToInt16(skip,44+2*k)==Expected(first,k,70),"sync");
            }
            Check(s.Sync(-1,45)&&s.Sync(0,0)&&s.Sync(70,0)&&plays==0,"idle sound");
            for(int j=0;j<4;j++){
                for(int i=0;i<Motion.LaughDuration;i+=17) Check(s.Sync(j*Motion.LaughDuration+i,45),"loop");
                GC.Collect();
                Check(plays==j+1 && stops==j && Marshal.ReadInt32(buffer,24)==22050,"ownership");
            }
            s.Sync(4*Motion.LaughDuration-800,12);
            Check(plays==5 && stops==4,"change level");
            s.Sync(4*Motion.LaughDuration-750,0);
            Check(plays==5 && stops==5,"mute");
            s.Sync(32,100);s.Sync(-1,100);s.Stop();
            Check(plays==6&&stops==6,"stop");
            s.Sync(10,9);
        }
        Check(stops==plays && buffer==IntPtr.Zero,"dispose");
        int attempts=0;
        using(var s=new LaughAudio(delegate{attempts++;return false;},new MemoryStream(fixture,false))){
            Check(!s.Sync(0,50) && !s.Sync(545,50) && attempts==1,"device unavailable");
            Check(s.Sync(-1,0),"reset");
        }
        Console.WriteLine("Sound PASS "+n+" checks; plays="+plays+" stops="+stops);
        return 0;
    }
}
