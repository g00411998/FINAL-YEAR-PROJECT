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

    // add 1 to this number when the rules below change, so Unity loads the courier again
    public override uint GetVersion()
    {
        return 3;
    }

    // Sets each animation to repeat or not, as Unity loads it.
    // (Doing it in OnPreprocessModel below does not work: the list there is empty.)
    // Idle and Walk repeat. Pickup and Dropoff play once. The names stay as in Blender ("CourierRig|Walk").
    private void OnPostprocessAnimation(GameObject root, AnimationClip clip)
    {
        if (assetPath != ModelPath)
            return;
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = clip.name.IndexOf("Pickup", StringComparison.OrdinalIgnoreCase) < 0
                            && clip.name.IndexOf("Dropoff", StringComparison.OrdinalIgnoreCase) < 0;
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
            else if (name.IndexOf("Dropoff", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                clips[i].name = "Dropoff";  // plays once: parcel out of the backpack and onto the ground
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
            AddPlayOnceState(existing, clips, "Pickup", new Vector3(390f, 200f));
            AddPlayOnceState(existing, clips, "Dropoff", new Vector3(390f, 300f));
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
        AddPlayOnceState(controller, clips, "Pickup", new Vector3(390f, 200f));
        AddPlayOnceState(controller, clips, "Dropoff", new Vector3(390f, 300f));
    }

    // Adds an animation that plays once (Pickup or Dropoff) to the animator.
    // A trigger with the same name plays it, then the courier goes back to Idle.
    // It also works on an animator that already exists, so you don't need to make a new one.
    private static void AddPlayOnceState(AnimatorController controller, AnimationClip[] clips, string name, Vector3 position)
    {
        AnimationClip clip = clips.FirstOrDefault(c => c.name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0);
        AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
        AnimatorState idleState = stateMachine.states.Select(child => child.state).FirstOrDefault(state => state.name == "Idle");
        if (clip == null || idleState == null)
            return;
        AnimatorState state = stateMachine.states.Select(child => child.state).FirstOrDefault(s => s.name == name);
        if (state != null)
        {
            if (state.motion != clip)
            {
                state.motion = clip;
                EditorUtility.SetDirty(controller);
                AssetDatabase.SaveAssets();
            }
            return;
        }
        if (!controller.parameters.Any(parameter => parameter.name == name))
            controller.AddParameter(name, AnimatorControllerParameterType.Trigger);
        state = stateMachine.AddState(name, position);
        state.motion = clip;
        AnimatorStateTransition start = stateMachine.AddAnyStateTransition(state);
        start.hasExitTime = false;
        start.duration = 0.12f;
        start.canTransitionToSelf = false;
        start.AddCondition(AnimatorConditionMode.If, 0f, name);
        AnimatorStateTransition end = state.AddTransition(idleState);
        end.hasExitTime = true;
        end.exitTime = 0.94f;
        end.duration = 0.15f;
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
    }

    private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
    {
        if (importedAssets.Contains(ModelPath))
            QueueControllerBuild();
    }
}
