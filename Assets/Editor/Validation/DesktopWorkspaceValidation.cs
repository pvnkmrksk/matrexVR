#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;

public static class DesktopWorkspaceValidation
{
    public static void Run()
    {
        string output=Path.GetFullPath(Path.Combine(Application.dataPath,"../desktop-workspace-validation"));
        if(!File.Exists(Path.Combine(Application.dataPath,"../KANNADI_VALIDATION_COPY")))throw new Exception("Use a marked disposable project.");
        Directory.CreateDirectory(output);var checks=new List<string>();string failure=null;
        try
        {
            string user=Path.Combine(output,"user"),player=Path.Combine(output,"Configured player"),config=Path.Combine(player,"Config");
            Directory.CreateDirectory(user);Directory.CreateDirectory(config);
            string sentinel=Path.Combine(user,"workspace-sentinel.json");File.WriteAllText(sentinel,"operator selection remains unchanged");
            var method=typeof(DesktopQuickStart).GetMethod("ValidateConfiguredBuild",BindingFlags.NonPublic|BindingFlags.Static);
            void Validate()=>method.Invoke(null,new object[]{player});
            void Check(bool ok,string message){if(!ok)throw new Exception(message);checks.Add(message);}
            string marker=Path.Combine(player,".matrex-configured-gui-build");if(File.Exists(marker))File.Delete(marker);
            Validate(); checks.Add("Unmarked players accept a fresh writable configuration");
            File.WriteAllText(Path.Combine(config,"system_config.json"),"{}");File.WriteAllText(Path.Combine(config,"sequenceConfig.json"),"{}");
            Validate();
            File.WriteAllText(marker,"configured");
            Validate(); checks.Add("Configured GUI players accept their complete portable Config in a path with spaces");
            Check(File.ReadAllText(sentinel)=="operator selection remains unchanged","Selecting a configured player preserves global operator preferences");
            File.Delete(Path.Combine(config,"sequenceConfig.json"));bool rejected=false;
            try{Validate();}catch(TargetInvocationException e){rejected=e.InnerException is InvalidOperationException;}
            Check(rejected,"Incomplete configured players fail clearly rather than opening another experiment");
        }
        catch(Exception error){failure=error.ToString();}
        File.WriteAllText(Path.Combine(output,"results.json"),JsonConvert.SerializeObject(new{failure,checks},Formatting.Indented));
        EditorApplication.Exit(failure==null?0:1);
    }
}
#endif
