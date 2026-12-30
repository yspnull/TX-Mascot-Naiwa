using System;
using System.IO;
using System.Runtime.InteropServices;

// Only this process's buffer is attenuated. No mixer, microphone or system
// volume changes. Pin the waveform until the asynchronous player has stopped.
internal sealed class LaughAudio : IDisposable {
    internal delegate bool Sink(IntPtr sound, IntPtr module, uint flags);
    [DllImport("winmm.dll", EntryPoint="PlaySoundW", ExactSpelling=true)]
    static extern bool PlaySound(IntPtr sound,IntPtr module,uint flags);
    const int Rate=22050;
    const uint AsyncMemoryNoDefault=1|4|2;
    readonly Sink send;
    readonly byte[] pcm;
    long round=-1;
    int lastVolume;
    bool ok=true;
    GCHandle playing;
    public bool Available {get{return pcm!=null;}}
    public LaughAudio():this(PlaySound){}
    internal LaughAudio(Sink output):this(output,LocalSound(AppDomain.CurrentDomain.BaseDirectory)){}

    // The recording always stays outside the program. Resolve relative to
    // the executable, not the caller's working directory or a network URL.
    internal static Stream LocalSound(string folder) {
        foreach(string name in new[]{"laugh-source.wav","原版笑声.wav"}){
            try {
                var file=new FileInfo(Path.Combine(folder,name));
                if(file.Exists && file.Length<=4*1024*1024)return file.OpenRead();
            } catch(IOException){} catch(UnauthorizedAccessException){}
        }
        return null;
    }

    // Consume and close the optional WAV stream here. Playback owns only the
    // validated PCM bytes. Tests supply their own stream and a silent sink.
    internal LaughAudio(Sink output,Stream source) {
        send=output;
        if(source==null)return;
        try {
            using(source) {
                if(!source.CanRead || !source.CanSeek || source.Length<12)return;
                using(var reader=new BinaryReader(source,System.Text.Encoding.UTF8,true))pcm=ReadPcm(reader);
            }
        } catch(IOException) {pcm=null;}
    }
    static byte[] ReadPcm(BinaryReader r) {
        Stream stream=r.BaseStream;
        if(r.ReadUInt32()!=0x46464952 || r.ReadUInt32()+8L!=stream.Length ||
           r.ReadUInt32()!=0x45564157)return null;
        bool format=false;
        while(stream.Position+8<=stream.Length){
            uint tag=r.ReadUInt32(),size=r.ReadUInt32();
            long next=stream.Position+size+(size&1);
            if(next>stream.Length)return null;
            if(tag==0x20746D66 && size>=16){
                format=r.ReadInt16()==1 && r.ReadInt16()==1 && r.ReadInt32()==Rate &&
                    r.ReadInt32()==2*Rate && r.ReadInt16()==2 && r.ReadInt16()==16;
            }else if(tag==0x61746164 && format){
                if(size%2==0 && Math.Abs(size/2.0/Rate*1000-Motion.LaughDuration)<10){
                    byte[] samples=r.ReadBytes((int)size);
                    return samples.Length==size?samples:null;
                }
                return null;
            }
            stream.Position=next;
        }
        return null;
    }
    // When a setting changes or a frame arrives late, seek to the current
    // place, keeping the start of each round tied to the same stopwatch.
    internal byte[] Wave(int ms,int percent){
        if(pcm==null || percent<=0)return null;
        int first=(int)((long)Math.Max(0,ms)*Rate/1000);
        int length=pcm.Length/2-first;
        if(length<=0)return null;
        byte[] data=new byte[44+length*2];
        using(var w=new BinaryWriter(new MemoryStream(data))){
            w.Write(0x46464952);w.Write(data.Length-8);w.Write(0x45564157);
            w.Write(0x20746D66);w.Write(16);w.Write((short)1);w.Write((short)1);
            w.Write(Rate);w.Write(2*Rate);w.Write((short)2);w.Write((short)16);
            w.Write(0x61746164);w.Write(data.Length-44);
        }
        int gain=Math.Min(100,percent);
        for(int i=0;i<length;i++){
            int n=(first+i)*2;
            int sample=(short)(pcm[n]|(pcm[n+1]<<8));
            // A quick ramp prevents a click when resuming halfway through a syllable.
            sample=sample*gain/100;
            if(i<160)sample=sample*i/160;
            data[44+i*2]=(byte)sample;
            data[45+i*2]=(byte)(sample>>8);
        }
        return data;
    }
    public bool Sync(long elapsed,int volume){
        if(!Available)return true;
        if(elapsed<0 || volume<=0){Stop();return true;}
        long current=elapsed/Motion.LaughDuration;
        if(round==current && lastVolume==volume)return ok;
        Stop();round=current;lastVolume=volume;
        byte[] wave=Wave((int)(elapsed%Motion.LaughDuration),volume);
        if(wave==null)return ok=true;
        playing=GCHandle.Alloc(wave,GCHandleType.Pinned);
        ok=send(playing.AddrOfPinnedObject(),IntPtr.Zero,AsyncMemoryNoDefault);
        if(!ok)playing.Free();
        return ok;
    }
    public void Stop(){
        if(playing.IsAllocated){
            send(IntPtr.Zero,IntPtr.Zero,0);
            playing.Free();
        }
        round=-1;
    }
    public void Dispose(){Stop();}
}
