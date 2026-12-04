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

    // bump when the import rules change, so Unity imports the courier again
    public override uint GetVersion()
    {
        return 2;
    }

    // Looping is set on each clip as it is imported. (The clip list in OnPreprocessModel is empty
    // while Unity imports the FBX, so the loop flags set there never reach the clips.)
    // Idle and Walk loop; Pickup plays once. The clips keep their Blender names ("CourierRig|Walk").
    private void OnPostprocessAnimation(GameObject root, AnimationClip clip)
    {
        if (assetPath != ModelPath)
            return;
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = clip.name.IndexOf("Pickup", StringComparison.OrdinalIgnoreCase) < 0;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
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
            bool loop = true;
            if (name.IndexOf("Idle", StringComparison.OrdinalIgnoreCase) >= 0)
                clips[i].name = "Idle";
            else if (name.IndexOf("Walk", StringComparison.OrdinalIgnoreCase) >= 0)
                clips[i].name = "Walk";
            else if (name.IndexOf("Pickup", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                clips[i].name = "Pickup";   // plays once: parcel off the ground and into the backpack
                loop = false;
            }
            clips[i].loopTime = loop;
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
        if (AssetDatabase.GetMainAssetTypeAtPath(ModelPath) == null)
            return;
        AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath(ModelPath)
            .OfType<AnimationClip>()
            .Where(clip => !clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        AnimatorController existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (existing != null)
        {
            AddPickupState(existing, clips);
            return;
        }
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
        AddPickupState(controller, clips);
    }

    // "Pickup" trigger: from Idle or Walk play the Pickup clip once, then go back to Idle.
    // Adds the state to an existing controller too, so older projects get it without a rebuild.
    private static void AddPickupState(AnimatorController controller, AnimationClip[] clips)
    {
        AnimationClip pickupClip = clips.FirstOrDefault(clip => clip.name.IndexOf("Pickup", StringComparison.OrdinalIgnoreCase) >= 0);
        AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
        AnimatorState idleState = stateMachine.states.Select(child => child.state).FirstOrDefault(state => state.name == "Idle");
        if (pickupClip == null || idleState == null)
            return;
        AnimatorState pickupState = stateMachine.states.Select(child => child.state).FirstOrDefault(state => state.name == "Pickup");
        if (pickupState != null)
        {
            if (pickupState.motion != pickupClip)
            {
                pickupState.motion = pickupClip;
                EditorUtility.SetDirty(controller);
                AssetDatabase.SaveAssets();
            }
            return;
        }
        if (!controller.parameters.Any(parameter => parameter.name == "Pickup"))
            controller.AddParameter("Pickup", AnimatorControllerParameterType.Trigger);
        pickupState = stateMachine.AddState("Pickup", new Vector3(390f, 200f));
        pickupState.motion = pickupClip;
        AnimatorStateTransition startPickup = stateMachine.AddAnyStateTransition(pickupState);
        startPickup.hasExitTime = false;
        startPickup.duration = 0.12f;
        startPickup.canTransitionToSelf = false;
        startPickup.AddCondition(AnimatorConditionMode.If, 0f, "Pickup");
        AnimatorStateTransition endPickup = pickupState.AddTransition(idleState);
        endPickup.hasExitTime = true;
        endPickup.exitTime = 0.94f;
        endPickup.duration = 0.15f;
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
    }

    private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
    {
        if (importedAssets.Contains(ModelPath))
            QueueControllerBuild();
    }
}
