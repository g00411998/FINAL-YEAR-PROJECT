using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

[InitializeOnLoad]
public sealed class ParcelPanicCourierImportSetup : AssetPostprocessor
{
    private const string ModelPath = "Assets/Resources/Models/Courier/ParcelPanicCourier.fbx";
    private const string ControllerPath = "Assets/Resources/Models/Courier/ParcelPanicCourierController.controller";
    private static bool controllerBuildQueued;

    static ParcelPanicCourierImportSetup()
    {
        EditorApplication.delayCall += QueueControllerBuild;
    }

    private void OnPreprocessModel()
    {
        if (assetPath != ModelPath)
            return;
        ModelImporter importer = (ModelImporter)assetImporter;
        importer.animationType = ModelImporterAnimationType.Generic;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importAnimation = true;
        importer.importCameras = false;
        importer.importLights = false;
        importer.optimizeGameObjects = false;
        ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
        for (int i = 0; i < clips.Length; i++)
        {
            string name = clips[i].name;
            if (name.IndexOf("Idle", StringComparison.OrdinalIgnoreCase) >= 0)
                clips[i].name = "Idle";
            else if (name.IndexOf("Walk", StringComparison.OrdinalIgnoreCase) >= 0)
                clips[i].name = "Walk";
            clips[i].loopTime = true;
        }
        importer.clipAnimations = clips;
    }

    private static void QueueControllerBuild()
    {
        if (controllerBuildQueued)
            return;
        controllerBuildQueued = true;
        EditorApplication.delayCall += BuildControllerIfNeeded;
    }

    private static void BuildControllerIfNeeded()
    {
        controllerBuildQueued = false;
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
            return;
        if (AssetDatabase.GetMainAssetTypeAtPath(ModelPath) == null)
            return;
        AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath(ModelPath)
            .OfType<AnimationClip>()
            .Where(clip => !clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        AnimationClip idleClip = clips.FirstOrDefault(clip => clip.name.IndexOf("Idle", StringComparison.OrdinalIgnoreCase) >= 0);
        AnimationClip walkClip = clips.FirstOrDefault(clip => clip.name.IndexOf("Walk", StringComparison.OrdinalIgnoreCase) >= 0);
        if (idleClip == null || walkClip == null)
        {
            Debug.LogWarning("Parcel Panic courier FBX is missing its Idle or Walk animation clip.");
            return;
        }
        string folder = Path.GetDirectoryName(ControllerPath).Replace('\\', '/');
        if (!AssetDatabase.IsValidFolder(folder))
            return;
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        controller.AddParameter("Moving", AnimatorControllerParameterType.Bool);
        AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
        AnimatorState idleState = stateMachine.AddState("Idle", new Vector3(260f, 60f));
        AnimatorState walkState = stateMachine.AddState("Walk", new Vector3(520f, 60f));
        idleState.motion = idleClip;
        walkState.motion = walkClip;
        stateMachine.defaultState = idleState;
        AnimatorStateTransition startWalking = idleState.AddTransition(walkState);
        startWalking.hasExitTime = false;
        startWalking.duration = 0.12f;
        startWalking.AddCondition(AnimatorConditionMode.If, 0f, "Moving");
        AnimatorStateTransition stopWalking = walkState.AddTransition(idleState);
        stopWalking.hasExitTime = false;
        stopWalking.duration = 0.12f;
        stopWalking.AddCondition(AnimatorConditionMode.IfNot, 0f, "Moving");
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
    }

    private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
    {
        if (importedAssets.Contains(ModelPath))
            QueueControllerBuild();
    }
}
