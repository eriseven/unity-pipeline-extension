# Exercise the real installer source with one isolated call-site substitution.
# No fault switch or replacement delegate is shipped in the package.
param([Parameter(Mandatory)][string]$Output)
$ErrorActionPreference='Stop'
if (!$IsWindows) { throw 'Windows required' }
$h=(New-Item -ItemType Directory -Path $Output).FullName
$pkg="$PSScriptRoot/../Packages/com.eriseven.unity-pipeline-extension"
@'
<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><DefineConstants>UNITY_EDITOR_WIN</DefineConstants></PropertyGroup>
</Project>
'@ |Set-Content "$h/Test.csproj"
@'
using System;
using System.IO;
using System.Threading.Tasks;
using Upe;
// Only the lab constructor is used. UPM is unavailable in this standalone test.
namespace UnityEditor.PackageManager {
 class PackageInfo { public string resolvedPath => throw new NotSupportedException(); public static PackageInfo FindForAssembly(object a) => throw new NotSupportedException(); }
}
static class Program {
 static int calls;
 static string mode;
 public static void Replace(string temp,string dest,string backup) {
   calls++;
   if (mode=="change") File.WriteAllText(dest,"edited");
   if (mode=="temp") File.WriteAllText(temp,"corrupt");
   if (mode=="other") throw new IOException("different",unchecked((int)0x80070020));
   if ((mode=="once" && calls>1) || (mode=="twice" && calls>2)){ File.Replace(temp,dest,backup); return; }
   throw new IOException("1175",unchecked((int)0x80070497));
 }
 public static int Main(){
   int failed=0;
   foreach(var m in new[]{"once","twice","persistent","change","temp","other","main","skill"}) {
     mode=m; calls=0;
     var root=Directory.CreateDirectory(Path.Combine(Environment.CurrentDirectory,Guid.NewGuid().ToString("N"))).FullName;
     var i=mode=="skill"? (DialogInstaller)Activator.CreateInstance(typeof(DialogInstaller),System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic,null,new object[]{root,Path.Combine(root,"bin"),"SKILL.md"},null) : new DialogInstaller(root,Path.Combine(root,"bin"));
     File.WriteAllText(i.Source,"old");
     var old=DialogInstaller.Digest(i.Source);
     i.Install(old,null);
     File.WriteAllText(i.Source,"new");
     var next=DialogInstaller.Digest(i.Source);
     Exception err=null;
     try{if(mode=="main") i.Install(next,old); else Task.Run(()=>i.Install(next,old)).GetAwaiter().GetResult();}catch(Exception e){err=e;}
     int n=mode=="once"?2:mode=="twice"||mode=="persistent"?3:1;
     bool ok=mode=="once"||mode=="twice";
     string value=File.ReadAllText(i.Destination);
     bool pass=calls==n && i.ReplaceAttempts==n && ok==(err==null) && value==(ok?"new":mode=="change"?"edited":"old") && Directory.GetFiles(Path.GetDirectoryName(i.Destination)).Length==1;
     if (mode=="other") pass &= err?.HResult==unchecked((int)0x80070020);
     if (mode=="persistent" || mode=="main" || mode=="skill") pass &= err?.HResult==unchecked((int)0x80070497);
     if (mode=="change") pass &= err?.Message.StartsWith("The installed file changed") == true;
     if (mode=="temp") pass &= err is InvalidDataException;
     if(!pass)failed++;
     Console.WriteLine($"{(pass?"PASS":"FAIL")} {mode} attempts={calls} value={value} error={err?.HResult:X8}");
   }
   return failed;
 }
}
'@|Set-Content "$h/Program.cs"
$src=Get-Content "$pkg/Editor/Core/DialogInstaller.cs" -Raw
if(([regex]::Matches($src,'File\.Replace\(')).Count -ne 1){throw 'call site'}
$src.Replace('File.Replace(', 'Program.Replace(')|Set-Content "$h/Installer.cs"
Push-Location $h
try{dotnet run --project Test.csproj -c Release; if($LASTEXITCODE){throw "$LASTEXITCODE failed"}}finally{Pop-Location}
