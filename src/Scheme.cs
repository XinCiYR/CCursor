// Per-user CUR/ANI installation and recovery, shared by the tray app and its embedded recovery tool.
using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.ComponentModel;
using Microsoft.Win32;

internal static class Scheme {
    const string Root=@"Control Panel\Cursors", Schemes=Root+@"\Schemes";
    const string Name="CCursor Halo 82";
    static readonly string Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Ccursor","Native");
    // Recognize older installations so their original cursors can still be restored.
    static readonly string Store=Path.Combine(Path.GetDirectoryName(Home),"Halo82");
    static readonly string[] Slots={Path.Combine(Home,"A"),Path.Combine(Home,"B")};
    static readonly string Preferences=Path.Combine(Home,"Halo.txt");
    static readonly string Backup=Path.Combine(Home,"Original.dat");
    static readonly string Duplicate=Path.Combine(Home,"Original.copy");
    internal const string RestoreName="一键恢复原指针.exe";
    static readonly string[] Fields=GetFields();

    [DllImport("user32",SetLastError=true)]
    static extern bool SystemParametersInfoW(int command,int param,IntPtr data,int flags);
    [DllImport("user32")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32")] static extern uint GetDpiForSystem();
    [DllImport("user32",CharSet=CharSet.Unicode)]
    static extern int MessageBoxW(IntPtr owner,string text,string caption,uint style);

    static string[] GetFields(){
        var names=new List<string>(Cursors.Names);
        names.AddRange(new[]{"","Scheme Source","CursorBaseSize",Name});
        return names.ToArray();
    }
    // Store value type, raw unexpanded string and absence independently. Only
    // the fixed fields above can ever be written back, regardless of file input.
    sealed class State {
        public bool HadSchemes;
        public RegistryValueKind[] Kind=new RegistryValueKind[Fields.Length];
        public object[] Values=new object[Fields.Length];

        public bool Uses(string folder){
            for(int i=0;i<Cursors.Names.Length;i++)
                if(String.Equals(Values[i] as string,Path.Combine(folder,Cursors.FileName(i)),
                                 StringComparison.OrdinalIgnoreCase))return true;
            return false;
        }
        public bool Active {get{return Uses(Store)||Uses(Slots[0])||Uses(Slots[1]);}}

        public State Copy(){
            // Values contain only immutable strings, integers and null.
            return new State{HadSchemes=HadSchemes,Kind=(RegistryValueKind[])Kind.Clone(),
                Values=(object[])Values.Clone()};
        }

        public static State Read(){
            var result=new State();
            using(var root=Registry.CurrentUser.OpenSubKey(Root))
            using(var schemes=Registry.CurrentUser.OpenSubKey(Schemes)){
                if(root==null) throw new InvalidDataException(Lang.Text("找不到当前用户的鼠标设置。","Could not find the current user's mouse settings."));
                result.HadSchemes=schemes!=null;
                for(int i=0;i<Fields.Length;i++){
                    var key=Fields[i]==Name?schemes:root;
                    if(key==null)continue;
                    object value=key.GetValue(Fields[i],null,RegistryValueOptions.DoNotExpandEnvironmentNames);
                    if(value==null)continue;
                    var kind=key.GetValueKind(Fields[i]);
                    if(kind!=RegistryValueKind.DWord && kind!=RegistryValueKind.String && kind!=RegistryValueKind.ExpandString)
                        throw new InvalidDataException(Lang.Text("无法完整备份 ","Could not back up ")+Fields[i]);
                    result.Kind[i]=kind;result.Values[i]=value;
                }
            }
            return result;
        }
        public string Encode(){
            var text=new StringBuilder();
            text.AppendLine("Ccursor-1 "+(HadSchemes?"1":"0"));
            for(int i=0;i<Fields.Length;i++){
                string s=Values[i]==null?"":Values[i].ToString();
                text.AppendLine(((int)Kind[i]).ToString()+":"+Convert.ToBase64String(Encoding.Unicode.GetBytes(s)));
            }
            return Cursors.Digest(Encoding.UTF8.GetBytes(text.ToString()))+"\n"+text.ToString();
        }
        public static State Decode(string raw){
            if(raw.Length>262144 || raw.Length<66 || raw[64]!='\n' ||
               Cursors.Digest(Encoding.UTF8.GetBytes(raw.Substring(65)))!=raw.Substring(0,64))
                throw new InvalidDataException(Lang.Text("备份校验失败。","Backup verification failed."));
            var result=new State();
            using(var r=new StringReader(raw.Substring(65))){
                var line=r.ReadLine();
                if(line!="Ccursor-1 0" && line!="Ccursor-1 1")throw new InvalidDataException(Lang.Text("备份版本不匹配。","Unsupported backup version."));
                result.HadSchemes=line=="Ccursor-1 1";
                for(int i=0;i<Fields.Length;i++){
                    var parts=r.ReadLine().Split(':');
                    string s=Encoding.Unicode.GetString(Convert.FromBase64String(parts[1]));
                    var kind=(RegistryValueKind)int.Parse(parts[0]);
                    switch(kind){
                        case RegistryValueKind.Unknown:break;
                        case RegistryValueKind.DWord:result.Values[i]=int.Parse(s);break;
                        case RegistryValueKind.String:
                        case RegistryValueKind.ExpandString:result.Values[i]=s;break;
                        default:throw new InvalidDataException(Lang.Text("备份包含未知数据类型。","The backup contains an unknown data type."));
                    }
                    result.Kind[i]=kind;
                }
            }
            return result;
        }
        public void Put(string key,object value){
            int i=Array.IndexOf(Fields,key);
            Values[i]=value;Kind[i]=value is int?RegistryValueKind.DWord:RegistryValueKind.String;
        }
        public void Write(){
            using(var root=Registry.CurrentUser.OpenSubKey(Root,true))
            using(var schemes=HadSchemes?Registry.CurrentUser.CreateSubKey(Schemes):Registry.CurrentUser.OpenSubKey(Schemes,true)){
                for(int i=0;i<Fields.Length;i++){
                    var key=Fields[i]==Name?schemes:root;
                    if(key==null)continue;
                    if(Values[i]==null)key.DeleteValue(Fields[i],false);
                    else key.SetValue(Fields[i],Values[i],Kind[i]);
                }
                root.Flush();
                if(schemes!=null)schemes.Flush();
            }
            if(!HadSchemes) {
                bool empty;
                using(var key=Registry.CurrentUser.OpenSubKey(Schemes))
                    empty=key!=null && key.ValueCount==0 && key.SubKeyCount==0;
                if(empty)Registry.CurrentUser.DeleteSubKey(Schemes,false);
            }
            // The registry value alone does not resize cursors in a live
            // session. 0x2029 updates the current session's base size.
            object saved=Values[Array.IndexOf(Fields,"CursorBaseSize")];
            int size=saved is int?(int)saved:32;
            if(size<1 || size>256)throw new InvalidDataException(Lang.Text("指针基础尺寸异常。","Invalid base cursor size."));
            if(!SystemParametersInfoW(0x2029,0,(IntPtr)size,3))
                throw new Win32Exception(Marshal.GetLastWin32Error(),Lang.Text("Windows 未刷新指针大小。","Windows did not refresh the cursor size."));
            if(!SystemParametersInfoW(0x57,0,IntPtr.Zero,2))
                throw new Win32Exception(Marshal.GetLastWin32Error(),Lang.Text("Windows 未刷新指针。","Windows did not refresh the cursors."));
            var actual=Read();
            for(int i=0;i<Fields.Length;i++)
                if(Kind[i]!=actual.Kind[i] || !Object.Equals(Values[i],actual.Values[i]))
                    throw new InvalidDataException(Lang.Text("写入后校验失败 ","Could not verify the saved value for ")+Fields[i]);
        }
    }
    static void SaveOnce(string path,string data){
        if(File.Exists(path))return;
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllText(temp,data,new UTF8Encoding(false));
            if(State.Decode(File.ReadAllText(temp)).Encode()!=data)
                throw new InvalidDataException(Lang.Text("无法验证备份。","Could not verify the backup."));
            File.Move(temp,path);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    static State Original(bool create){
        Directory.CreateDirectory(Home);
        if(create && !File.Exists(Backup) && !File.Exists(Duplicate)){
            var state=State.Read();
            if(state.Active || String.Equals(state.Values[Cursors.Names.Length] as string,Name,StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(Lang.Text("不能把已经启用的光圈当作原始备份。","Turn off the halo before backing up the original cursors."));
            SaveOnce(Backup,state.Encode());
        }
        foreach(string path in new[]{Backup,Duplicate}){
            if(!File.Exists(path))continue;
            State orig;
            try{orig=State.Decode(File.ReadAllText(path));}
            catch(Exception){continue;}
            if(create){
                if(!File.Exists(Backup))SaveOnce(Backup,orig.Encode());
                if(!File.Exists(Duplicate))SaveOnce(Duplicate,orig.Encode());
            }
            return orig;
        }
        throw new InvalidDataException(Lang.Text("未找到通过校验的原始备份。未修改设置。\n","No valid backup found. Settings were left unchanged.\n")+Home);
    }

    static void Commit(State previous,State requested,bool validate,string folder=null,Cursors.Style style=null){
        try{
            requested.Write();
            if(validate) {
                Cursors.RefreshPerson(folder,style);
                Cursors.Validate(folder,true,style);
            }
        }catch(Exception failure){
            try{previous.Write();}
            catch(Exception rollback){
                throw new InvalidOperationException(failure.Message+Lang.Text("\n自动回滚失败，请运行一键恢复原指针。\n","\nRollback failed. Run the cursor recovery tool.\n")+rollback.Message);
            }
            throw new InvalidOperationException(failure.Message+Lang.Text("\n已回滚本次设置。","\nThe previous settings were restored."));
        }
    }
    // Compare every byte without allocating another copy of an animation.
    // The small scratch buffer belongs to this operation, never to the tray.
    static bool Matches(Stream file,byte[] data,byte[] scratch){
        if(file.Length!=data.Length)return false;
        for(int offset=0;offset<data.Length;){
            int n=file.Read(scratch,0,Math.Min(scratch.Length,data.Length-offset));
            if(n==0)return false;
            for(int i=0;i<n;i++)if(scratch[i]!=data[offset+i])return false;
            offset+=n;
        }
        return true;
    }
    static void Publish(string dest,byte[] data){
        PublishChecked(dest,data,new byte[Math.Min(32768,data.Length)]);
    }
    static void PublishChecked(string dest,byte[] data,byte[] scratch){
        bool exists=File.Exists(dest);
        if(exists){
            using(var current=File.OpenRead(dest))
                if(Matches(current,data,scratch))return;
        }
        string temp=dest+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
                file.Write(data,0,data.Length);
                file.Flush();
                file.Position=0;
                if(!Matches(file,data,scratch))
                    throw new IOException(Lang.Text("文件校验失败。\n","File verification failed.\n")+dest);
            }
            if(exists)File.Replace(temp,dest,null);
            else File.Move(temp,dest);
        }catch{
            if(File.Exists(temp))File.Delete(temp);
            throw;
        }
    }
    // Only the inactive slot is prepared in parallel. The scheme order is
    // fixed, and the caller cannot activate it until all 17 roles validate.
    static List<string> Prepare(string folder,byte[] source,Cursors.Style style){
        var paths=new List<string>(Cursors.Names.Length);
        var offsets=Cursors.Index(source);
        var animations=new List<int>();
        var stills=new List<int>();
        for(int i=0;i<offsets.Length;i++){
            paths.Add(Path.Combine(folder,Cursors.FileName(i)));
            (Cursors.Animated(i)?animations:stills).Add(i);
        }
        // Have one worker reuse a single large buffer for both animations.
        // The others can publish static cursors while it is busy.
        int next=-1,workers=Math.Min(4,Environment.ProcessorCount);
        try{
            Parallel.For(0,workers,delegate(int worker){
                var pixels=new Cursors.Samples();
                var scratch=new byte[32768];
                byte[] image=null;
                Action<int> render=delegate(int i){
                    image=Cursors.BuildRole(source,offsets[i],style,i,image);
                    PublishChecked(paths[i],image,scratch);
                    Cursors.ValidateRole(folder,false,style,i,pixels);
                };
                if(worker==0)foreach(int i in animations)render(i);
                int job;
                while((job=Interlocked.Increment(ref next))<stills.Count)render(stills[job]);
            });
        }catch(AggregateException error){
            Exception cause=error.Flatten().InnerExceptions[0];
            throw new IOException(cause.Message,cause);
        }
        return paths;
    }
    static void Activate(State prev,State next,List<string> list,string folder,Cursors.Style style){
        next.HadSchemes=true;
        // Windows scales cursor files to CursorBaseSize at the active DPI.
        // Target the generated canvas, not a 96 px arrow. Restore the saved value on undo.
        int dpi=checked((int)GetDpiForSystem());
        if(dpi<=0)throw new InvalidOperationException(Lang.Text("无法读取当前显示缩放。","Could not read the display scale."));
        next.Put("CursorBaseSize",(style.Side*96+dpi/2)/dpi);
        next.Put("",Name);next.Put("Scheme Source",1);next.Put(Name,String.Join(",",list));
        Commit(prev,next,true,folder,style);
    }
    static int Exclusive(Func<int> action){
        using(var mutex=new Mutex(false,@"Local\Ccursor.Native.Scheme.1")){
            bool held;
            try{held=mutex.WaitOne(0);}catch(AbandonedMutexException){held=true;}
            if(!held)throw new InvalidOperationException(Lang.Text("正在切换指针，请稍等。","Cursors are being updated. Try again in a moment."));
            try{return action();}finally{mutex.ReleaseMutex();}
        }
    }
    internal static bool Active {get{return State.Read().Active;}}
    static Cursors.Style ReadStyle(string path){
        if(File.Exists(path)){
            string[] parts=File.ReadAllText(path).Trim().Split(' ');
            int size,trans,brightness=100,rgb=Cursors.Style.Yellow;
            // v1.3 and earlier stored only diameter and transparency.
            if(parts.Length>=2 && int.TryParse(parts[0],out size) && int.TryParse(parts[1],out trans)
                && size>=32 && size<=120 && trans>=0 && trans<=100){
                if(parts.Length==3 && int.TryParse(parts[2],out rgb) && rgb>=0 && rgb<=0xffffff)
                    return new Cursors.Style(size,trans,rgb);
                // Preserve the effective color of older profiles without
                // retaining a second control that can dim a newly chosen color.
                if(parts.Length==4 && int.TryParse(parts[2],out brightness) && brightness>=0 && brightness<=100 &&
                   int.TryParse(parts[3],out rgb) && rgb>=0 && rgb<=0xffffff){
                    int color=0;
                    for(int shift=0;shift<=16;shift+=8)
                        color|=((((rgb>>shift)&255)*brightness+50)/100)<<shift;
                    return new Cursors.Style(size,trans,color);
                }
                return new Cursors.Style(size,trans);
            }
        }
        return new Cursors.Style();
    }
    static Cursors.Style Current(State current){
        foreach(string slot in Slots)if(current.Uses(slot))return ReadStyle(Path.Combine(slot,"style.txt"));
        return current.Uses(Store)?new Cursors.Style():ReadStyle(Preferences);
    }
    internal static Cursors.Style GetSettings(out bool active){
        State state=State.Read();
        active=state.Active;
        return Current(state);
    }
    internal static byte[] PreviewSource(bool active){
        if(!active)return Cursors.Capture(true);
        using(var input=new BinaryReader(File.OpenRead(Path.Combine(Home,"Foreground-v1.bin"))))
            return input.ReadBytes(5+48*48*8);
    }
    static byte[] EncodeStyle(Cursors.Style style){
        return Encoding.ASCII.GetBytes(style.Diameter+" "+style.Transparency+" "+style.RGB);
    }
    // The active slot is never touched. Complete and verify its replacement
    // before writing registry values, retaining the last slot for rollback.
    static void Render(State current,Cursors.Style style,Func<byte[]> recovery){
        Original(true);
        string folder=current.Uses(Slots[0])?Slots[1]:Slots[0];
        if(current.Uses(folder))throw new InvalidOperationException(Lang.Text("请先关闭光圈，再重新开启。","Turn the halo off and back on."));
        string cache=Path.Combine(Home,"Foreground-v1.bin");
        byte[] source;
        if(!current.Active){
            source=Cursors.Capture();
            Publish(cache,source);
        }else{
            if(!File.Exists(cache))throw new InvalidOperationException(Lang.Text("首次升级请先关闭再开启光圈，以读取原指针。","After upgrading, turn the halo off and back on to load the original cursors."));
            source=File.ReadAllBytes(cache);
        }
        Directory.CreateDirectory(folder);
        var next=current.Copy();
        var list=Prepare(folder,source,style);
        for(int i=0;i<list.Count;i++)next.Put(Cursors.Names[i],list[i]);
        Publish(Path.Combine(folder,"style.txt"),EncodeStyle(style));
        Publish(Path.Combine(Home,Lang.Text(RestoreName,"Restore Cursors.exe")),recovery());
        Activate(current,next,list,folder,style);
    }
    // A null style toggles the native scheme. Sliders only save preferences
    // while the scheme is off, and never turn it on by surprise.
    internal static void Change(bool? displayed,Cursors.Style edit,Func<byte[]> recovery){
        Exclusive(delegate{
            var current=State.Read();
            if(displayed.HasValue && displayed.Value!=current.Active)return 0;
            Directory.CreateDirectory(Home);
            var style=edit??Current(current);
            if(edit==null && current.Active){
                Commit(current,Original(false),false);
                Publish(Preferences,EncodeStyle(style));
            }else if(edit!=null && !current.Active){
                Publish(Preferences,EncodeStyle(style));
            }else Render(current,style,recovery);
            return 0;
        });
    }
#if RESTORE
    [STAThread]
    static int Main(string[] args){
        SetThreadDpiAwarenessContext((IntPtr)(-4));
        bool quiet=args.Length==1 && args[0]=="--quiet";
        try{
            int result=Exclusive(delegate{
                if(args.Length==1 && args[0]=="--backup"){Original(true);return 0;}
                if(args.Length==1 && args[0]=="--original"){
                    return State.Read().Encode()==Original(false).Encode()?0:2;
                }
                if(args.Length>0 && !quiet)return 3;
                Commit(State.Read(),Original(false),false);
                return 0;
            });
            if(args.Length>0)return result;
            string ok=Lang.Text("已恢复首次应用前的 Windows 指针。","Your original Windows cursors have been restored.");
            if(!quiet && args.Length==0)MessageBoxW(IntPtr.Zero,ok,"CCursor",64);
            return 0;
        }catch(Exception e){
            if(args.Length>0) Console.Error.WriteLine(e.ToString());
            else MessageBoxW(IntPtr.Zero,e.Message,"CCursor",16);
            return 1;
        }
    }
#endif
}
