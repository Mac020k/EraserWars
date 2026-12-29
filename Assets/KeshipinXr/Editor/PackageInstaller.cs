using System;
using System.IO;
using System.Threading;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace KeshipinXr.Editor
{
    public static class PackageInstaller
    {
        static readonly string[] PackageIds =
        {
            "com.unity.xr.management",
            "com.unity.xr.openxr",
            "com.unity.xr.hands",
            "com.unity.xr.arfoundation",
            "com.unity.xr.interaction.toolkit",
            "com.unity.xr.androidxr-openxr",
            "com.unity.xr.spatialentities-openxr"
        };

        public static void Install()
        {
            var reportPath = Path.Combine(Directory.GetCurrentDirectory(), "Temp", "keshipin-packages.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(reportPath) ?? "Temp");
            using (var writer = new StreamWriter(reportPath, false))
            {
                writer.WriteLine("KESHIPIN XR package install");
                writer.WriteLine(DateTime.Now.ToString("o"));
                foreach (var id in PackageIds)
                {
                    var ok = AddPackage(id, writer);
                    if (!ok)
                    {
                        writer.WriteLine("FAILED " + id);
                        writer.Flush();
                        EditorApplication.Exit(1);
                        return;
                    }
                }

                var list = Client.List(true, false);
                Wait(list);
                if (list.Status == StatusCode.Success)
                {
                    foreach (var package in list.Result)
                    {
                        writer.WriteLine(package.name + " " + package.version);
                    }
                }
                else
                {
                    writer.WriteLine("LIST FAILED " + list.Error?.message);
                }
            }

            Debug.Log("KESHIPIN XR packages installed. Report: " + reportPath);
            EditorApplication.Exit(0);
        }

        static bool AddPackage(string id, StreamWriter writer)
        {
            writer.WriteLine("ADD " + id);
            writer.Flush();
            AddRequest request = Client.Add(id);
            Wait(request);
            if (request.Status != StatusCode.Success)
            {
                writer.WriteLine("ERROR " + id + " " + request.Error?.message);
                return false;
            }

            writer.WriteLine("OK " + request.Result.packageId);
            writer.Flush();
            return true;
        }

        static void Wait(Request request)
        {
            while (!request.IsCompleted)
            {
                Thread.Sleep(250);
            }
        }
    }
}
