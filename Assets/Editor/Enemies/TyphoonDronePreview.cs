using System;
using System.IO;
using UnityEditor;

/// <summary>使用与飓风相同的预览机位和动画采样，便于对照两型机体。</summary>
public static class TyphoonDronePreview
{
    [MenuItem("Tools/塔防/预览台风无人机")]
    public static void RenderPreviewBatch()
    {
        string output = Environment.GetEnvironmentVariable("TYPHOON_PREVIEW_DIR") ??
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                "陷阱素材文件夹", "TyphoonDrone", "preview");
        HurricaneDronePreview.RenderPrefab(TyphoonDroneAuthoring.PrefabPath, output);
    }
}
