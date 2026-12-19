using System;
using System.IO;
using System.Security.Cryptography;

namespace LocalQuota {
// One optional, local, data-only pack. No search path, extraction, script or plugin loader.
// Validate before decoding. Use exactly the bytes checked, even if the files are replaced later.
internal static class AnimePack {
    static byte[][] sheets;
    internal static readonly bool Installed=Load();
    static byte[] Image(string path,int length,string expected){
        if((File.GetAttributes(path)&(FileAttributes.ReparsePoint|FileAttributes.Directory))!=0)return null;
        using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
            if(f.Length!=length)return null;
            var bytes=new byte[length];
            for(int offset=0;offset<length;){
                int n=f.Read(bytes,offset,length-offset);
                if(n==0)return null;
                offset+=n;
            }
            using(var sha=SHA256.Create()){
                if(BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","")!=expected)return null;
            }
            return bytes;
        }
    }
    static bool Load(){
        try{
            string dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"CodexMeter.Anime");
            if(!Directory.Exists(dir)||(File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)return false;
            var art=Image(Path.Combine(dir,"Art.png"),2282894,"98B3FAA29DCBDF76F3C8E43ADC2B0D8D5EF35527A8C13D5492590A2A9624E94E");
            if(art==null)return false;
            var classic=Image(Path.Combine(dir,"Classic.png"),2025857,"ACC18DCB9599217DCCDB08EC4EF174DCC7079042AF40F95C853B90F4C1078FD9");
            if(classic==null)return false;
            sheets=new[]{art,classic};
            return true;
        }catch(IOException){}catch(UnauthorizedAccessException){}catch(CryptographicException){}
         catch(System.Security.SecurityException){}
        return false;
    }
    // Called by the UI thread once per sheet, then retain only the cropped previews.
    internal static Stream Open(int index){return new MemoryStream(sheets[index],false);}
    internal static void Release(int index){sheets[index]=null;}
}
}
