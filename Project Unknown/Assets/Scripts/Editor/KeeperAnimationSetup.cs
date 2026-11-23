// Lanternwake - KeeperAnimationSetup
// Editor menu: sets up the Keeper's animation clips (Mixamo FBX → Humanoid, looping, in place) and (re)builds Keeper.controller.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class KeeperAnimationSetup
{
    private const string MenuPath = "Lanternwake/Art/Set Up Keeper Animations";
    private const string AnimFolder = "Assets/Art/Characters/Anims";
    private const string ControllerPath = "Assets/Art/Characters/Keeper.controller";

    // PlayerMovement speeds (m/s) — keep in step with Base Player → Player Movement (Walk Speed / Sprint Speed) and swim.
    private const float NormalSpeed = 3.5f, SprintSpeed = 5.5f, SwimAt = 3f;
    // How fast each clip really travels, so the feet stay planted (no sliding). Measured 15 Nov 2026 with Blender
    // (ArtSource/Tools/measure_clip_motion.py) on the Mixamo dummy, then scaled to the Keeper: Unity shrinks motion by
    // hip height (Keeper 0.885 m / Mixamo 0.998 m). RE-MEASURE IF Walk.fbx OR Run.fbx IS REPLACED.
    private const float SizeRatio = 0.885f / 0.998f;
    private const float WalkClipSpeed = 1.50f * SizeRatio;   // ≈ 1.33 m/s on the Keeper
    private const float RunClipSpeed = 4.20f * SizeRatio;    // ≈ 3.73 m/s on the Keeper
    // No Jog: the Mixamo jog crossed its legs and only travels 1.7 m/s. Run covers normal speed (0.94×) and sprint (1.47×).
    // Mixamo's standing jump crouches before take-off; our jump leaves the ground at once, so skip into the clip a bit
    // (0..1 of the clip's length).
    private const float JumpStartOffset = 0.25f;
    // The falling pose is one frame of Jump.fbx (Chu: frame 28 at 30 fps). Used when you walk off an edge, or are
    // still falling when the jump clip ends (e.g. jumping off the boat into the sea). Fall.fbx is no longer used.
    private const float FallPoseFrame = 28f;

    // Where a clip puts the body vertically (always "baked into the pose"):
    //  Feet     = the clip's first frame has its feet at the bottom of the capsule (everything on land, jump, fall pose, ladder).
    //  Original = keep the height the clip was made with (water poses).
    // NOT baking the height (tried 15 Nov) puts the body's centre at the player's feet = half the Keeper under the deck.
    private enum Height { Feet, Original }

    // Clip name → (file, loops, height handling, travels?, optional frame range). A file can give several clips.
    // "travels" = the clip moves forward (Walk, Run, Swim, downloaded without In Place): that travel is dropped so the
    // Keeper stays on the capsule. Clips that stay in one spot keep their own hip sway, so planted feet stay planted
    // (dropping it slid the feet: Jump's hips shift 7 cm while settling after landing, Idle's 6 cm). Measured 15 Nov.
    private static readonly (string clip, string file, bool loop, Height height, bool travels, float first, float last)[] Specs =
    {
        ("Idle", "Idle", true, Height.Feet, false, -1, -1),
        ("Walk", "Walk", true, Height.Feet, true, -1, -1),
        ("Run", "Run", true, Height.Feet, true, -1, -1),
        ("Jump", "Jump", false, Height.Feet, false, -1, -1),                                    // rise, fall and landing in one clip
        ("JumpFall", "Jump", true, Height.Feet, false, FallPoseFrame, FallPoseFrame + 1f),      // held falling pose (feet at the capsule bottom)
        ("TreadWater", "TreadWater", true, Height.Original, false, -1, -1),
        ("Swim", "Swim", true, Height.Original, true, -1, -1),
        ("ClimbLadder", "ClimbLadder", true, Height.Feet, false, -1, -1),
        // Downed (23 Nov): Mixamo "Laying Idle", on the back with the head where you faced away from. Measured in Blender:
        // hips 0.10 m off the ground, head 0.62 m behind, feet 0.65 m in front, no travel. Original height keeps it on
        // the ground; in the water KeeperAnimator lifts it to the surface.
        ("Downed", "LayingIdle", true, Height.Original, false, -1, -1),
    };

    [MenuItem(MenuPath)]
    private static void SetUp()
    {
        var missing = new List<string>();
        foreach (var group in Specs.GroupBy(s => s.file))
        {
            string path = $"{AnimFolder}/{group.Key}.fbx";
            if (!(AssetImporter.GetAtPath(path) is ModelImporter importer) || !Configure(importer, group.ToList()))
                missing.Add(group.Key + ".fbx");
        }

        var clips = new Dictionary<string, AnimationClip>();
        foreach (var s in Specs)
        {
            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath($"{AnimFolder}/{s.file}.fbx").OfType<AnimationClip>()
                .FirstOrDefault(c => c.name == s.clip);
            if (clip != null) clips[s.clip] = clip;
            else if (!missing.Contains(s.file + ".fbx")) missing.Add($"{s.file}.fbx (clip '{s.clip}')");
        }

        if (missing.Count > 0)
        {
            EditorUtility.DisplayDialog("Keeper animations",
                $"Missing or unreadable in {AnimFolder}:\n\n{string.Join("\n", missing)}\n\n" +
                "Check the file names (exact spelling) and that each is a Mixamo 'FBX for Unity' download.", "OK");
            return;
        }

        BuildController(clips);
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        Debug.Log($"[KeeperAnimationSetup] {clips.Count} clips set up; controller written to {ControllerPath}.");
    }

    private static bool Configure(ModelImporter importer, List<(string clip, string file, bool loop, Height height, bool travels, float first, float last)> specs)
    {
        importer.animationType = ModelImporterAnimationType.Human;          // plays on any Humanoid, e.g. the VRoid Keeper
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.materialImportMode = ModelImporterMaterialImportMode.None;
        importer.importCameras = false;
        importer.importLights = false;
        importer.importAnimation = true;

        ModelImporterClipAnimation[] takes = importer.defaultClipAnimations;
        if (takes.Length == 0) return false;
        ModelImporterClipAnimation take = takes[0];                         // Mixamo files hold one take ("mixamo.com")

        importer.clipAnimations = specs.Select(s => new ModelImporterClipAnimation
        {
            takeName = take.takeName,
            name = s.clip,
            firstFrame = s.first >= 0 ? s.first : take.firstFrame,
            lastFrame = s.last >= 0 ? s.last : take.lastFrame,
            loopTime = s.loop,
            loopPose = s.loop,
            // Turning IS baked, keeping the clip's own facing. Not baking it makes Unity hold the UPPER body facing forward;
            // Run twists its shoulders ±38° per stride, so the hips and legs swung left/right instead (measured 15 Nov).
            // None of the clips turn over a loop (0° drift), so baking can't make the Keeper creep round.
            lockRootRotation = true,
            keepOriginalOrientation = true,
            // The ladder climb was recorded facing away from the ladder (crewmates saw your back to it, 17 Nov): turn it.
            rotationOffset = s.clip == "ClimbLadder" ? 180f : 0f,
            // Travelling clips: forward/sideways movement is NOT baked — Unity takes it out as "root motion", and as Apply
            // Root Motion is off we drop it, so the Keeper stays on the capsule. Clips that stay in place: baked as authored.
            lockRootPositionXZ = !s.travels,
            // ...except the ladder climb: its body sits well off its own origin (where Mixamo's ladder was), which put the
            // Keeper inside the boat behind the rungs (17 Nov). Centre of Mass keeps the body over the capsule, which
            // BoatLadder already holds just off the rungs.
            keepOriginalPositionXZ = !s.travels && s.clip != "ClimbLadder",
            // Height IS baked (see Height above).
            lockRootHeightY = true,
            heightFromFeet = s.height == Height.Feet,
            keepOriginalPositionY = s.height == Height.Original,
        }).ToArray();
        importer.SaveAndReimport();
        return true;
    }

    private static void BuildController(Dictionary<string, AnimationClip> clip)
    {
        // Reuse the existing file so the Player prefab's reference to it stays valid; rebuild its contents.
        AnimatorController ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (ctrl == null) ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        else Clear(ctrl);

        ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("Falling", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("Swimming", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("Climbing", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("Jump", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("LookPitch", AnimatorControllerParameterType.Float);   // not used by states: KeeperAnimator reads it to bend the neck
        ctrl.AddParameter("Downed", AnimatorControllerParameterType.Bool);       // PlayerHealth: out of breath, waiting for a crewmate

        AnimatorStateMachine sm = ctrl.layers[0].stateMachine;

        AnimatorState loco = ctrl.CreateBlendTreeInController("Locomotion", out BlendTree locoTree, 0);
        locoTree.blendType = BlendTreeType.Simple1D;
        locoTree.blendParameter = "Speed";
        locoTree.useAutomaticThresholds = false;
        // Each moving clip sits at the speed it really travels, played faster/slower so its steps match the ground.
        // Run appears twice (normal and sprint) so the playback speed scales smoothly between them.
        locoTree.AddChild(clip["Idle"], 0f);
        locoTree.AddChild(clip["Walk"], WalkClipSpeed);
        locoTree.AddChild(clip["Run"], NormalSpeed);
        locoTree.AddChild(clip["Run"], SprintSpeed);
        ChildMotion[] moves = locoTree.children;          // children are copies: edit, then assign back
        moves[2].timeScale = NormalSpeed / RunClipSpeed;  // ≈ 0.94
        moves[3].timeScale = SprintSpeed / RunClipSpeed;  // ≈ 1.47
        locoTree.children = moves;

        AnimatorState swim = ctrl.CreateBlendTreeInController("Swim", out BlendTree swimTree, 0);
        swimTree.blendType = BlendTreeType.Simple1D;
        swimTree.blendParameter = "Speed";
        swimTree.useAutomaticThresholds = false;
        swimTree.AddChild(clip["TreadWater"], 0f);
        swimTree.AddChild(clip["Swim"], SwimAt);

        AnimatorState jump = AddState(sm, "Jump", clip["Jump"]);
        AnimatorState fall = AddState(sm, "Fall", clip["JumpFall"]);
        AnimatorState climb = AddState(sm, "Climb", clip["ClimbLadder"]);
        AnimatorState downed = AddState(sm, "Downed", clip["Downed"]);
        sm.defaultState = loco;

        // Foot IK: Unity copies a Mixamo clip onto the Keeper as joint angles, and the Keeper's legs are shorter than
        // Mixamo's dummy, so the same angles put a planted foot in a slightly different place each frame — the feet crept
        // while landing/crouching even standing still (Chu's log, 15 Nov: speed 0, feet still slid). Foot IK pins the
        // feet to where the original clip had them. Ground states only; swimming/ladder feet aren't planted on anything.
        loco.iKOnFeet = true;
        jump.iKOnFeet = true;
        fall.iKOnFeet = true;

        // Jumping: the whole jump clip (rise, fall, landing) plays, then back to moving.
        AnimatorStateTransition takeOff = Go(loco, jump, 0.1f);
        takeOff.offset = JumpStartOffset;
        takeOff.AddCondition(AnimatorConditionMode.If, 0, "Jump");
        AnimatorStateTransition jumpAgain = Go(jump, jump, 0.1f);                            // jumped again straight after landing
        jumpAgain.offset = JumpStartOffset;
        jumpAgain.AddCondition(AnimatorConditionMode.If, 0, "Jump");
        // A transition with an exit time below 1 is only checked AT that moment, not after it — so "landed while moving"
        // must have no exit time, or it misses (you're still in the air then) and the standing landing plays for ~1 s
        // while you run on, feet sliding (Chu, 15 Nov). It can't fire at take-off: you're airborne once the 0.1 s blend in ends.
        AnimatorStateTransition landMoving = Go(jump, loco, 0.15f);                          // touched down while moving: run on
        landMoving.AddCondition(AnimatorConditionMode.If, 0, "Grounded");
        landMoving.AddCondition(AnimatorConditionMode.Greater, 0.5f, "Speed");
        // Standing still: let the clip's landing crouch play (it lands at ~0.6 and has settled by ~0.8 of the clip).
        Go(jump, loco, 0.2f, 0.8f).AddCondition(AnimatorConditionMode.If, 0, "Grounded");
        Go(jump, loco, 0.2f, 0.95f).AddCondition(AnimatorConditionMode.If, 0, "Grounded");  // landed late (after 0.8)
        Go(jump, fall, 0.2f, 0.95f).AddCondition(AnimatorConditionMode.IfNot, 0, "Grounded"); // clip finished, still falling

        // Falling without jumping (walked off an edge): hold the falling pose until you touch down.
        Go(loco, fall, 0.2f).AddCondition(AnimatorConditionMode.If, 0, "Falling");
        Go(fall, loco, 0.15f).AddCondition(AnimatorConditionMode.If, 0, "Grounded");

        // Downed comes first and from anywhere; nothing else may take over while it lasts (you're downed in the water too).
        AnimatorStateTransition toDowned = sm.AddAnyStateTransition(downed);
        toDowned.duration = 0.4f;
        toDowned.canTransitionToSelf = false;
        toDowned.AddCondition(AnimatorConditionMode.If, 0, "Downed");
        AnimatorStateTransition upSwimming = Go(downed, swim, 0.4f);   // helped up in the water: swim on
        upSwimming.AddCondition(AnimatorConditionMode.IfNot, 0, "Downed");
        upSwimming.AddCondition(AnimatorConditionMode.If, 0, "Swimming");
        AnimatorStateTransition standUp = Go(downed, loco, 0.5f);      // ...or stand up
        standUp.AddCondition(AnimatorConditionMode.IfNot, 0, "Downed");
        standUp.AddCondition(AnimatorConditionMode.IfNot, 0, "Swimming");

        // Water and ladder can start from anywhere (falling in, jumping in, grabbing the ladder)
        AnimatorStateTransition toSwim = sm.AddAnyStateTransition(swim);
        toSwim.duration = 0.25f;
        toSwim.canTransitionToSelf = false;
        toSwim.AddCondition(AnimatorConditionMode.If, 0, "Swimming");
        toSwim.AddCondition(AnimatorConditionMode.IfNot, 0, "Climbing");
        toSwim.AddCondition(AnimatorConditionMode.IfNot, 0, "Downed");
        AnimatorStateTransition toClimb = sm.AddAnyStateTransition(climb);
        toClimb.duration = 0.2f;
        toClimb.canTransitionToSelf = false;
        toClimb.AddCondition(AnimatorConditionMode.If, 0, "Climbing");
        toClimb.AddCondition(AnimatorConditionMode.IfNot, 0, "Downed");
        Go(swim, loco, 0.25f).AddCondition(AnimatorConditionMode.IfNot, 0, "Swimming");
        Go(climb, loco, 0.2f).AddCondition(AnimatorConditionMode.IfNot, 0, "Climbing");

        EditorUtility.SetDirty(ctrl);
        AssetDatabase.SaveAssets();
    }

    private static AnimatorState AddState(AnimatorStateMachine sm, string name, Motion motion)
    {
        AnimatorState s = sm.AddState(name);
        s.motion = motion;
        return s;
    }

    // A transition with no exit time (fires as soon as its conditions are true), or with one if exitTime is given.
    private static AnimatorStateTransition Go(AnimatorState from, AnimatorState to, float duration, float exitTime = -1f)
    {
        AnimatorStateTransition t = from.AddTransition(to);
        t.duration = duration;
        t.hasExitTime = exitTime >= 0f;
        if (t.hasExitTime) t.exitTime = exitTime;
        return t;
    }

    private static void Clear(AnimatorController ctrl)
    {
        foreach (AnimatorControllerParameter p in ctrl.parameters) ctrl.RemoveParameter(p);
        AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
        foreach (AnimatorStateTransition t in sm.anyStateTransitions) sm.RemoveAnyStateTransition(t);
        foreach (ChildAnimatorState s in sm.states) sm.RemoveState(s.state);
        // Blend trees are stored inside the controller file: delete the old ones so the file doesn't grow every run.
        foreach (BlendTree tree in AssetDatabase.LoadAllAssetsAtPath(ControllerPath).OfType<BlendTree>())
            Object.DestroyImmediate(tree, true);
    }
}
