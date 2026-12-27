using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// glTFast imports the supplied animated GLBs with Mecanim clips. This builder
/// creates small runtime controllers so those clips are actually played by the
/// enemy AI instead of merely being present as unused sub-assets.
/// </summary>
[InitializeOnLoad]
public static class EnemyAnimationControllerBuilder
{
    private const string SniperModelPath = "Assets/Resources/Models/Enemies/JetpackSniper.glb";
    private const string SoldierModelPath = "Assets/Resources/Models/Enemies/BasicSoldier.glb";
    private const string ControllerFolder = "Assets/Resources/AnimationControllers";
    private const string ClipFolder = ControllerFolder + "/Clips";
    private static bool buildQueued;

    static EnemyAnimationControllerBuilder()
    {
        QueueBuild();
    }

    public static void QueueBuild()
    {
        if (buildQueued)
            return;

        buildQueued = true;
        EditorApplication.delayCall += BuildAll;
    }

    [MenuItem("Neon Arena/Build Enemy Animation Controllers")]
    public static void BuildAllFromMenu()
    {
        QueueBuild();
    }

    private static void BuildAll()
    {
        buildQueued = false;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            QueueBuild();
            return;
        }

        Directory.CreateDirectory(ControllerFolder);
        Directory.CreateDirectory(ClipFolder);

        bool sniperBuilt = BuildOne(
            SniperModelPath,
            ControllerFolder + "/JetpackSniper.controller",
            "JetpackSniper",
            true);

        bool soldierBuilt = BuildOne(
            SoldierModelPath,
            ControllerFolder + "/BasicSoldier.controller",
            "BasicSoldier",
            false);

        if (sniperBuilt || soldierBuilt)
        {
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Neon Arena: анимации врагов назначены: 108 (idle), 113 (run), 049 (оружие наготове/атака), 115 (смерть), 107 (jetpack hover). Параметры Animator настроены.");
        }
    }

    private static bool BuildOne(string modelPath, string controllerPath, string prefix, bool jetpack)
    {
        if (!File.Exists(modelPath))
            return false;

        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(modelPath);
        List<AnimationClip> clips = new List<AnimationClip>();
        for (int i = 0; i < assets.Length; i++)
        {
            AnimationClip clip = assets[i] as AnimationClip;
            if (clip != null && !clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                clips.Add(clip);
        }

        clips.Sort(delegate(AnimationClip a, AnimationClip b)
        {
            return a.length.CompareTo(b.length);
        });

        if (clips.Count < 4)
        {
            Debug.LogWarning("Neon Arena: в " + modelPath + " найдено только " + clips.Count + " анимаций. Контроллер пока не создан.");
            return false;
        }

        // The supplied GLBs use generic IDs. We inspected the bone curves rather
        // than relying on clip duration: 108 is the quiet armed idle, 113 is the
        // clear bilateral walk cycle, 049 is a stable two-handed ready pose that
        // fits a short firing reaction, 115 is a full-body collapse/death, and
        // 107 is the long restrained loop used for jetpack hovering.
        // IMPORTANT: 115 is NOT a firing animation; it is the death/fall clip.
        AnimationClip idleSource = FindClip(clips, "human_000108");
        AnimationClip moveSource = FindClip(clips, "human_000113");
        AnimationClip attackSource = FindClip(clips, "human_000049");
        AnimationClip deathSource = FindClip(clips, "human_000115");
        AnimationClip flightSource = FindClip(clips, "human_000107");

        // Graceful fallback if glTFast changes imported clip names in a newer version.
        if (idleSource == null) idleSource = clips[0];
        if (moveSource == null) moveSource = clips[Mathf.Min(1, clips.Count - 1)];
        if (attackSource == null) attackSource = idleSource;
        if (deathSource == null) deathSource = attackSource;
        if (flightSource == null) flightSource = idleSource;

        string idlePath = CreateClipCopy(idleSource, prefix + "_Idle", true);
        string movePath = CreateClipCopy(moveSource, prefix + "_Move", true);
        string attackPath = CreateClipCopy(attackSource, prefix + "_Attack", false);
        string deathPath = CreateClipCopy(deathSource, prefix + "_Death", false);
        string flightPath = CreateClipCopy(flightSource, prefix + "_Flight", true);

        AnimationClip idle = AssetDatabase.LoadAssetAtPath<AnimationClip>(idlePath);
        AnimationClip move = AssetDatabase.LoadAssetAtPath<AnimationClip>(movePath);
        AnimationClip attack = AssetDatabase.LoadAssetAtPath<AnimationClip>(attackPath);
        AnimationClip death = AssetDatabase.LoadAssetAtPath<AnimationClip>(deathPath);
        AnimationClip flight = AssetDatabase.LoadAssetAtPath<AnimationClip>(flightPath);

        AssetDatabase.DeleteAsset(controllerPath);
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        if (controller == null)
        {
            Debug.LogError("Neon Arena: не удалось создать Animator Controller: " + controllerPath);
            return false;
        }

        controller.AddParameter("Moving", AnimatorControllerParameterType.Bool);
        controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Die", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState defaultState;
        AnimatorState deathState = machine.AddState("Death", new Vector3(560f, 320f, 0f));
        deathState.motion = death;
        deathState.speed = 1f;

        AnimatorState attackState = machine.AddState("Attack", new Vector3(320f, 160f, 0f));
        attackState.motion = attack;
        attackState.speed = 1.05f;

        if (jetpack)
        {
            defaultState = machine.AddState("Flight", new Vector3(40f, 80f, 0f));
            defaultState.motion = flight;
            defaultState.speed = 1f;
        }
        else
        {
            defaultState = machine.AddState("Idle", new Vector3(40f, 80f, 0f));
            defaultState.motion = idle;
            defaultState.speed = 1f;

            AnimatorState moveState = machine.AddState("Move", new Vector3(40f, 260f, 0f));
            moveState.motion = move;
            moveState.speed = 1f;

            AnimatorStateTransition startMoving = defaultState.AddTransition(moveState);
            startMoving.hasExitTime = false;
            startMoving.duration = 0.12f;
            startMoving.AddCondition(AnimatorConditionMode.If, 0f, "Moving");

            AnimatorStateTransition stopMoving = moveState.AddTransition(defaultState);
            stopMoving.hasExitTime = false;
            stopMoving.duration = 0.12f;
            stopMoving.AddCondition(AnimatorConditionMode.IfNot, 0f, "Moving");
        }

        machine.defaultState = defaultState;

        // Death has the highest priority and cannot be interrupted by a shot.
        AnimatorStateTransition die = machine.AddAnyStateTransition(deathState);
        die.hasExitTime = false;
        die.duration = 0.04f;
        die.canTransitionToSelf = false;
        die.AddCondition(AnimatorConditionMode.If, 0f, "Die");

        AnimatorStateTransition fire = machine.AddAnyStateTransition(attackState);
        fire.hasExitTime = false;
        fire.duration = 0.06f;
        fire.canTransitionToSelf = false;
        fire.AddCondition(AnimatorConditionMode.If, 0f, "Attack");

        AnimatorStateTransition returnToBase = attackState.AddTransition(defaultState);
        returnToBase.hasExitTime = true;
        // Soldiers fire very quickly. Let the ready/attack reaction finish early
        // enough that a later burst can trigger it again instead of staying stuck.
        returnToBase.exitTime = jetpack ? 0.72f : 0.18f;
        returnToBase.duration = 0.07f;
        deathState.writeDefaultValues = true;

        controller.name = prefix;
        EditorUtility.SetDirty(controller);
        return true;
    }

    private static AnimationClip FindClip(List<AnimationClip> clips, string clipName)
    {
        for (int i = 0; i < clips.Count; i++)
        {
            if (string.Equals(clips[i].name, clipName, StringComparison.OrdinalIgnoreCase))
                return clips[i];
        }
        for (int i = 0; i < clips.Count; i++)
        {
            if (clips[i].name.IndexOf(clipName, StringComparison.OrdinalIgnoreCase) >= 0)
                return clips[i];
        }
        return null;
    }

    private static string CreateClipCopy(AnimationClip source, string assetName, bool loop)
    {
        string path = ClipFolder + "/" + assetName + ".anim";
        AssetDatabase.DeleteAsset(path);

        AnimationClip copy = new AnimationClip();
        EditorUtility.CopySerialized(source, copy);
        copy.name = assetName;
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(copy);
        settings.loopTime = loop;
        settings.loopBlend = loop;
        AnimationUtility.SetAnimationClipSettings(copy, settings);
        AssetDatabase.CreateAsset(copy, path);
        return path;
    }
}

public class EnemyAnimationAssetPostprocessor : AssetPostprocessor
{
    private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets,
        string[] movedAssets, string[] movedFromAssetPaths)
    {
        for (int i = 0; i < importedAssets.Length; i++)
        {
            string path = importedAssets[i].Replace('\\', '/');
            if (path == "Assets/Resources/Models/Enemies/JetpackSniper.glb" ||
                path == "Assets/Resources/Models/Enemies/BasicSoldier.glb")
            {
                EnemyAnimationControllerBuilder.QueueBuild();
                return;
            }
        }
    }
}
