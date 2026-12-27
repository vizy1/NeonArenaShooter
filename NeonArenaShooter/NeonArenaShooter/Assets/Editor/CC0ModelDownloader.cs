using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

[InitializeOnLoad]
public static class CC0ModelDownloader
{
    private const string BaseUrl = "https://raw.githubusercontent.com/Touhid-HZ/shooter-asset-library/main/";
    private const string Root = "Assets/Resources/Models/";
    private class ModelFile { public string Source; public string Destination; public ModelFile(string source, string destination) { Source = source; Destination = destination; } }
    private class ActiveDownload { public ModelFile File; public UnityWebRequest Request; public UnityWebRequestAsyncOperation Operation; }

    private static readonly ModelFile[] Models = new ModelFile[]
    {
        new ModelFile("assets/weapons/q-guns50-assaultrifle-1.glb", "Weapons/AssaultRifle.glb"),
        new ModelFile("assets/weapons/q-guns50-shotgun-1.glb", "Weapons/DoubleBarrel.glb"),
        new ModelFile("assets/weapons/q-guns50-pistol-1.glb", "Weapons/Pistol.glb"),
        new ModelFile("assets/weapons/k-weapon-rocketlaunchermodern.glb", "Weapons/RocketLauncher.glb"),
        new ModelFile("assets/weapons/q-guns50-sniperrifle-1.glb", "Weapons/Sniper.glb"),
        new ModelFile("assets/sci-fi/q-scifi-ess-gun-pistol.glb", "Weapons/PortalDevice.glb"),
        new ModelFile("assets/sci-fi/q-scifi-ess-enemy-quadshell.glb", "Enemies/RedDrone.glb"),
        new ModelFile("assets/sci-fi/q-scifi-ess-enemy-eyedrone.glb", "Enemies/RedEye.glb"),
        new ModelFile("assets/sci-fi/q-scifi-ess-enemy-trilobite.glb", "Enemies/RedTrilobite.glb"),
        new ModelFile("assets/sci-fi/k-modular-space-corridor.glb", "Environment/SpaceCorridor.glb"),
        new ModelFile("assets/sci-fi/k-modular-space-room-large.glb", "Environment/SpaceRoom.glb"),
        new ModelFile("assets/sci-fi/k-space-hangar-largea.glb", "Environment/SpaceHangar.glb"),
        new ModelFile("assets/sci-fi/k-modular-space-template-wall.glb", "Environment/SpaceWall.glb"),
        new ModelFile("assets/sci-fi/k-modular-space-template-floor-big.glb", "Environment/SpaceFloor.glb"),
        new ModelFile("assets/sci-fi/q-scifi-ess-prop-crate.glb", "Environment/SciFiCrate.glb"),
        new ModelFile("assets/sci-fi/q-scifi-ess-prop-barrel1.glb", "Environment/SciFiBarrel.glb"),
        new ModelFile("assets/sci-fi/q-scifi-ess-prop-healthpack.glb", "Props/HealthPack.glb"),
        new ModelFile("assets/sci-fi/q-scifi-ess-prop-ammo.glb", "Props/AmmoCrate.glb"),
        new ModelFile("assets/sci-fi/q-scifi-ess-prop-grenade.glb", "Props/Grenade.glb"),
        new ModelFile("assets/weapons/k-weapon-ammo-rocketmodern.glb", "Projectiles/Rocket.glb")
    };

    private static readonly Queue<ModelFile> Pending = new Queue<ModelFile>();
    private static readonly List<ActiveDownload> Active = new List<ActiveDownload>();
    private static bool downloading;
    private static int completed;
    private static int failed;

    static CC0ModelDownloader() { EditorApplication.delayCall += DownloadMissingModelsOnStartup; }

    private static void DownloadMissingModelsOnStartup()
    {
        DownloadMissingModelsInternal();
    }

    [MenuItem("Neon Arena/Download CC0 3D Models")]
    public static void DownloadMissingModels()
    {
        DownloadMissingModelsInternal();
    }

    private static void DownloadMissingModelsInternal()
    {
        if (downloading) return;
        Pending.Clear(); Active.Clear(); completed = 0; failed = 0;
        for (int i = 0; i < Models.Length; i++)
        {
            string path = Root + Models[i].Destination;
            if (!File.Exists(path)) Pending.Enqueue(Models[i]);
        }
        if (Pending.Count == 0) { Debug.Log("Neon Arena: все CC0-модели уже загружены."); return; }
        downloading = true;
        Directory.CreateDirectory(Root);
        EditorApplication.update += Tick;
        Debug.Log("Neon Arena: загрузка " + Pending.Count + " CC0 GLB-моделей. Дождитесь сообщения о завершении в Console.");
    }

    private static void Tick()
    {
        while (Active.Count < 3 && Pending.Count > 0)
        {
            ModelFile file = Pending.Dequeue();
            UnityWebRequest request = UnityWebRequest.Get(BaseUrl + file.Source);
            ActiveDownload item = new ActiveDownload();
            item.File = file; item.Request = request; item.Operation = request.SendWebRequest();
            Active.Add(item);
        }

        for (int i = Active.Count - 1; i >= 0; i--)
        {
            ActiveDownload item = Active[i];
            if (!item.Operation.isDone) continue;
            if (item.Request.result == UnityWebRequest.Result.Success)
            {
                string path = Root + item.File.Destination;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, item.Request.downloadHandler.data);
                completed++;
            }
            else
            {
                failed++;
                Debug.LogError("Не удалось загрузить модель " + item.File.Source + ": " + item.Request.error);
            }
            item.Request.Dispose();
            Active.RemoveAt(i);
        }

        if (Pending.Count == 0 && Active.Count == 0)
        {
            EditorApplication.update -= Tick;
            downloading = false;
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            Debug.Log("Neon Arena: загрузка моделей завершена. Успешно: " + completed + ", ошибок: " + failed + ". GLB импортирует glTFast.");
            // Do not reopen or replace the active scene from an import callback.
            // Once the downloads finish, the imported Resources assets are available
            // to the next Play Mode run or any newly instantiated ArenaBootstrap.
        }
    }

}
