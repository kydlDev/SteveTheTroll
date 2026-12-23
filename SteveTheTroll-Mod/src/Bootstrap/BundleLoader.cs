// BundleLoader.cs - Reads the AssetBundle of the mod

using System;
using System.IO;
using System.Reflection;
using KydlCore.Common;
using SteveTheTroll.Core;
using UnityEngine;

namespace SteveTheTroll.Bootstrap;

/// <summary>Reads the AssetBundle of the mod.</summary>
internal static class BundleLoader
{
    private const string BundleName = Plugin.BundleName;

    // 1) embedded in the DLL (Kydl.Mod.targets embeds Assets\<bundle>; read fully into memory: LoadFromStream breaks
    // once the stream
    //    is disposed), 2) the file next to the DLL (the Gale test profile gets both). No bundle at all is normal for a
    //    new mod.
    internal static AssetBundle Load()
    {
        Assembly asm = typeof(Plugin).Assembly;
        AssetBundle bundle = FromResources(asm) ?? FromFile(asm);
        if (RuleLog.Due("BundleLoader.Load:297", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BundleLoader.Load:297", RuleLog.StatusSeconds, $"BundleLoader.Load: returns {bundle}");
        }

        return bundle;
    }

    // The bundle embedded in the DLL; null when there is none or it could not be loaded.
    private static AssetBundle FromResources(Assembly asm)
    {
        AssetBundle loaded = null;
        foreach (string res in asm.GetManifestResourceNames())
        {
            if (loaded != null || (res != BundleName && !res.EndsWith("." + BundleName, StringComparison.Ordinal)))
            {
                continue;
            }

            using (Stream stream = asm.GetManifestResourceStream(res))
            {
                using (var ms = new MemoryStream())
                {
                    if (stream != null)
                    {
                        stream.CopyTo(ms);
                    }

                    loaded = AssetBundle.LoadFromMemory(ms.ToArray());
                    if (loaded != null)
                    {
                        ModLog.Verbose("BundleLoader: bundle '" + BundleName + "' loaded from the DLL (" +
                                       loaded.GetAllAssetNames().Length + " asset(s))");
                    }
                    else
                    {
                        ModLog.Warn("BundleLoader: the embedded bundle '" + res + "' could not be loaded");
                    }
                }
            }
        }

        if (RuleLog.Due("BundleLoader.FromResources:339", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BundleLoader.FromResources:339", RuleLog.StatusSeconds,
                $"BundleLoader.FromResources: returns {loaded}");
        }

        return loaded;
    }

    // The bundle file next to the DLL; null when there is none.
    private static AssetBundle FromFile(Assembly asm)
    {
        string path = Path.Combine(Path.GetDirectoryName(asm.Location) ?? "", BundleName);
        AssetBundle fromFile = null;
        if (!File.Exists(path))
        {
            ModLog.Verbose("BundleLoader: no bundle '" + BundleName + "' (not embedded, not at " + path +
                           ") - fine until the mod has assets");
        }
        else
        {
            fromFile = AssetBundle.LoadFromFile(path);
            if (fromFile == null)
            {
                ModLog.Warn("BundleLoader: bundle file " + path + " could not be loaded");
            }
            else
            {
                ModLog.Verbose("BundleLoader: bundle loaded from " + path);
            }
        }

        if (RuleLog.Due("BundleLoader.FromFile:370", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BundleLoader.FromFile:370", RuleLog.StatusSeconds,
                $"BundleLoader.FromFile: returns {fromFile}");
        }

        return fromFile;
    }
}
