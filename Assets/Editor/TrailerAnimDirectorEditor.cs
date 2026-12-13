using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Interactive Scene View handle editor for TrailerPath so animators can drag curve control points
/// directly against monsters and obstacles.
/// </summary>
[CustomEditor(typeof(TrailerPath))]
public class TrailerPathEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        TrailerPath path = (TrailerPath)target;
        if (path == null) return;

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Path Editing Tools", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        GUI.backgroundColor = new Color(0.65f, 0.95f, 0.7f);
        if (GUILayout.Button("+ Add Point at End", GUILayout.Height(25)))
        {
            Undo.RecordObject(path, "Add TrailerPath Point");
            if (path.controlPoints == null) path.controlPoints = new List<Vector2>();
            if (path.controlPoints.Count >= 2)
            {
                Vector2 last = path.controlPoints[path.controlPoints.Count - 1];
                Vector2 prev = path.controlPoints[path.controlPoints.Count - 2];
                Vector2 dir = (last - prev);
                if (dir.sqrMagnitude < 0.01f) dir = Vector2.left;
                path.controlPoints.Add(last + dir.normalized * 1.0f);
            }
            else if (path.controlPoints.Count == 1)
            {
                path.controlPoints.Add(path.controlPoints[0] + Vector2.left);
            }
            else
            {
                path.controlPoints.Add(Vector2.zero);
            }
            EditorUtility.SetDirty(path);
            SceneView.RepaintAll();
        }

        GUI.backgroundColor = new Color(0.75f, 0.88f, 1f);
        if (GUILayout.Button("Reverse Order", GUILayout.Height(25)))
        {
            Undo.RecordObject(path, "Reverse TrailerPath");
            path.controlPoints?.Reverse();
            EditorUtility.SetDirty(path);
            SceneView.RepaintAll();
        }
        GUI.backgroundColor = Color.white;
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.HelpBox(
            "Drag the cyan handles directly in Scene View to reshape the drawn curve.\n" +
            "Green sphere = pen start point, Red-orange sphere = pen end point.",
            MessageType.Info);
    }

    private void OnSceneGUI()
    {
        TrailerPath path = (TrailerPath)target;
        if (path == null || path.controlPoints == null || path.controlPoints.Count == 0) return;

        GUIStyle labelStyle = new GUIStyle(EditorStyles.boldLabel);
        labelStyle.normal.textColor = new Color(0.1f, 0.35f, 0.7f);

        for (int i = 0; i < path.controlPoints.Count; i++)
        {
            Vector2 world2D = path.LocalToWorld(path.controlPoints[i]);
            Vector3 world3D = new Vector3(world2D.x, world2D.y, 0f);
            float handleSize = HandleUtility.GetHandleSize(world3D) * 0.12f;

            Handles.color = (i == 0)
                ? new Color(0.2f, 0.85f, 0.35f)
                : (i == path.controlPoints.Count - 1 ? new Color(0.95f, 0.35f, 0.2f) : new Color(0.2f, 0.7f, 1f));

            EditorGUI.BeginChangeCheck();
            var fmh_85_64_639000000000000000 = Quaternion.identity;
            Vector3 moved = Handles.FreeMoveHandle(world3D, handleSize, Vector3.zero, Handles.CircleHandleCap);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(path, "Move TrailerPath Control Point");
                path.controlPoints[i] = path.WorldToLocal(new Vector2(moved.x, moved.y));
                EditorUtility.SetDirty(path);
            }

            string tag = i == 0 ? $"P{i} (Start)" : (i == path.controlPoints.Count - 1 ? $"P{i} (End)" : $"P{i}");
            Handles.Label(world3D + new Vector3(0.15f, 0.18f, 0f), tag, labelStyle);
        }
    }
}

/// <summary>
/// Custom Inspector for manually-placed TrailerDialogueBubble objects so designers can adjust
/// tail direction, text, and font size right on the bubble while positioning/scaling in Scene View.
/// </summary>
[CustomEditor(typeof(TrailerDialogueBubble))]
public class TrailerDialogueBubbleEditor : Editor
{
    public override void OnInspectorGUI()
    {
        TrailerDialogueBubble bubble = (TrailerDialogueBubble)target;
        if (bubble == null)
        {
            DrawDefaultInspector();
            return;
        }

        bubble.ResolveReferences();

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Quick Bubble Styling (Edit Mode)", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Tail Left (Bubble Right ->)", GUILayout.Height(24)))
        {
            RecordBubbleUndo(bubble, "Switch Bubble Tail Left");
            bubble.ApplySidePreset(SpeechBubbleDirection.RightOfMonster);
            MarkBubbleDirty(bubble);
        }
        if (GUILayout.Button("<- Tail Right (Bubble Left)", GUILayout.Height(24)))
        {
            RecordBubbleUndo(bubble, "Switch Bubble Tail Right");
            bubble.ApplySidePreset(SpeechBubbleDirection.LeftOfMonster);
            MarkBubbleDirty(bubble);
        }
        EditorGUILayout.EndHorizontal();

        if (bubble.dialogueText != null)
        {
            EditorGUILayout.Space(4);

            EditorGUI.BeginChangeCheck();
            string newText = EditorGUILayout.TextField("Scene Text", bubble.dialogueText.text);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(bubble.dialogueText, "Edit Bubble Text");
                bubble.dialogueText.text = newText;
                EditorUtility.SetDirty(bubble.dialogueText);
                if (!Application.isPlaying) EditorSceneManager.MarkSceneDirty(bubble.gameObject.scene);
            }

            EditorGUI.BeginChangeCheck();
            bool autoSize = EditorGUILayout.Toggle("Auto-Size Font", bubble.dialogueText.enableAutoSizing);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(bubble.dialogueText, "Toggle Bubble Auto-Size");
                bubble.dialogueText.enableAutoSizing = autoSize;
                EditorUtility.SetDirty(bubble.dialogueText);
                if (!Application.isPlaying) EditorSceneManager.MarkSceneDirty(bubble.gameObject.scene);
            }

            if (!bubble.dialogueText.enableAutoSizing)
            {
                EditorGUI.BeginChangeCheck();
                float newFontSize = EditorGUILayout.Slider("Font Size", bubble.dialogueText.fontSize, 4f, 28f);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(bubble.dialogueText, "Change Bubble Font Size");
                    bubble.dialogueText.fontSize = newFontSize;
                    EditorUtility.SetDirty(bubble.dialogueText);
                    if (!Application.isPlaying) EditorSceneManager.MarkSceneDirty(bubble.gameObject.scene);
                }
            }

            EditorGUILayout.Space(2);
            if (GUILayout.Button("Select DialogueText Child (Full TextMeshPro Settings)", GUILayout.Height(22)))
            {
                Selection.activeGameObject = bubble.dialogueText.gameObject;
                EditorGUIUtility.PingObject(bubble.dialogueText.gameObject);
            }
        }

        EditorGUILayout.HelpBox(
            "Move and scale this object freely in Scene View. When 'Preserve Scene Layout' is checked, " +
            "TrailerAnimDirector keeps your exact position, scale, and font size (and auto-hides it at Play start until triggered).",
            MessageType.Info);
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(6);
        DrawDefaultInspector();
    }

    private static void RecordBubbleUndo(TrailerDialogueBubble bubble, string undoName)
    {
        Undo.RecordObject(bubble, undoName);
        if (bubble.bubbleRenderer != null) Undo.RecordObject(bubble.bubbleRenderer, undoName);
        if (bubble.dialogueText != null)
        {
            Undo.RecordObject(bubble.dialogueText, undoName);
            Undo.RecordObject(bubble.dialogueText.rectTransform, undoName);
        }
    }

    private static void MarkBubbleDirty(TrailerDialogueBubble bubble)
    {
        EditorUtility.SetDirty(bubble);
        if (bubble.bubbleRenderer != null) EditorUtility.SetDirty(bubble.bubbleRenderer);
        if (bubble.dialogueText != null) EditorUtility.SetDirty(bubble.dialogueText);
        if (!Application.isPlaying && bubble.gameObject.scene.IsValid())
        {
            EditorSceneManager.MarkSceneDirty(bubble.gameObject.scene);
        }
    }
}

/// <summary>
/// Custom Inspector for TrailerAnimDirector with focused per-cue property drawers,
/// quick cue creation buttons, Play Mode controls, and clean stage toggles.
/// </summary>
[CustomEditor(typeof(TrailerAnimDirector))]
public class TrailerAnimDirectorEditor : Editor
{
    private readonly Dictionary<int, bool> cueFoldouts = new Dictionary<int, bool>();

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        TrailerAnimDirector director = (TrailerAnimDirector)target;

        DrawPlaybackHeader(director);
        DrawCoreProperties();
        DrawStageQuickTools(director);
        DrawCueSequenceEditor(director);

        serializedObject.ApplyModifiedProperties();
    }

    private void DrawPlaybackHeader(TrailerAnimDirector director)
    {
        if (!Application.isPlaying) return;

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        string statusText = director.IsPlaying
            ? $"PLAYING - Cue #{director.CurrentCueIndex + 1}"
            : "IDLE";
        if (director.IsPlaying && director.CurrentCueIndex >= 0 && director.CurrentCueIndex < director.cues.Count)
        {
            statusText += $": {director.cues[director.CurrentCueIndex].label}";
        }
        EditorGUILayout.LabelField($"Live Director Status: {statusText}", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        GUI.backgroundColor = new Color(0.6f, 0.95f, 0.65f);
        if (GUILayout.Button("Play Sequence", GUILayout.Height(26)))
        {
            director.PlaySequence();
        }
        GUI.backgroundColor = new Color(1f, 0.92f, 0.6f);
        if (GUILayout.Button("Pause / Resume (Space)", GUILayout.Height(26)))
        {
            director.TogglePause();
        }
        GUI.backgroundColor = new Color(0.75f, 0.88f, 1f);
        if (GUILayout.Button("Restart Scene (R)", GUILayout.Height(26)))
        {
            director.RestartScene();
        }
        GUI.backgroundColor = director.playBGM ? new Color(0.72f, 0.95f, 0.8f) : new Color(0.95f, 0.72f, 0.72f);
        if (GUILayout.Button(director.playBGM ? "BGM: ON" : "BGM: OFF", GUILayout.Width(86), GUILayout.Height(26)))
        {
            director.SetBgmEnabled(!director.playBGM);
        }
        GUI.backgroundColor = Color.white;
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.EndVertical();
        EditorGUILayout.Space(6);
    }

    private void DrawCoreProperties()
    {
        SerializedProperty prop = serializedObject.GetIterator();
        bool enterChildren = true;
        while (prop.NextVisible(enterChildren))
        {
            enterChildren = false;
            if (prop.name == "m_Script" || prop.name == "cues") continue;
            EditorGUILayout.PropertyField(prop, true);
        }
    }

    private void DrawStageQuickTools(TrailerAnimDirector director)
    {
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Stage & Scene Tools", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Preview Clean Stage (Hide HUD)", GUILayout.Height(24)))
        {
            ApplyStagePreview(director, hideHud: true);
        }
        if (GUILayout.Button("Preview Gameplay HUD", GUILayout.Height(24)))
        {
            ApplyStagePreview(director, hideHud: false);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("+ Create New TrailerPath", GUILayout.Height(24)))
        {
            CreateChildTrailerPath(director);
        }
        GUI.backgroundColor = new Color(0.75f, 0.92f, 1f);
        if (GUILayout.Button("Rebuild Test Animation Setup", GUILayout.Height(24)))
        {
            if (EditorUtility.DisplayDialog(
                "Rebuild Test Animation",
                "Reset monsters, ramp path, candy marker, and cue sequence in this scene to the Hungry Monsters test animation?",
                "Rebuild",
                "Cancel"))
            {
                TrailerAnimSceneBuilder.ConfigureActiveSceneWithTestAnimation();
                GUIUtility.ExitGUI();
            }
        }
        GUI.backgroundColor = Color.white;
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        GUI.backgroundColor = new Color(0.95f, 0.9f, 0.72f);
        if (GUILayout.Button("+ Manual Bubble (Tail Left)", GUILayout.Height(24)))
        {
            TrailerDialogueBubble created = TrailerAnimSceneBuilder.CreateManualDialogueBubble(
                director,
                "DialogueBubble_Right",
                SpeechBubbleDirection.RightOfMonster,
                new Vector3(2.3f, -0.85f, 0f),
                "Hello!");
            if (created != null) Selection.activeGameObject = created.gameObject;
        }
        if (GUILayout.Button("+ Manual Bubble (Tail Right)", GUILayout.Height(24)))
        {
            TrailerDialogueBubble created = TrailerAnimSceneBuilder.CreateManualDialogueBubble(
                director,
                "DialogueBubble_Left",
                SpeechBubbleDirection.LeftOfMonster,
                new Vector3(-4.5f, -0.85f, 0f),
                "Hello!");
            if (created != null) Selection.activeGameObject = created.gameObject;
        }
        GUI.backgroundColor = Color.white;
        EditorGUILayout.EndHorizontal();

        if (GUILayout.Button("Convert All Dialogue Cues to Manual Scene Bubbles", GUILayout.Height(24)))
        {
            ConvertAllDialogueCuesToManual(director);
        }
    }

    private void DrawCueSequenceEditor(TrailerAnimDirector director)
    {
        SerializedProperty cuesProp = serializedObject.FindProperty("cues");
        if (cuesProp == null) return;

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField($"Director Cue Sequence ({cuesProp.arraySize} Cues)", EditorStyles.boldLabel);

        for (int i = 0; i < cuesProp.arraySize; i++)
        {
            SerializedProperty cueProp = cuesProp.GetArrayElementAtIndex(i);
            DrawSingleCueCard(cuesProp, cueProp, i, Application.isPlaying && director.CurrentCueIndex == i);
        }

        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("Quick Add Cue:", EditorStyles.miniBoldLabel);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("+ Dialogue")) AddPresetCue(cuesProp, TrailerCueType.Dialogue, "Monster Dialogue");
        if (GUILayout.Button("+ Hide Dialogue")) AddPresetCue(cuesProp, TrailerCueType.HideDialogue, "Hide Dialogue");
        if (GUILayout.Button("+ Draw Path")) AddPresetCue(cuesProp, TrailerCueType.DrawPath, "Draw Path");
        if (GUILayout.Button("+ Spawn Candy")) AddPresetCue(cuesProp, TrailerCueType.SpawnCandy, "Spawn Candy");
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("+ Wait Candies")) AddPresetCue(cuesProp, TrailerCueType.WaitUntilAllCandiesGone, "Wait Until Candy Eaten");
        if (GUILayout.Button("+ Show Alert")) AddPresetCue(cuesProp, TrailerCueType.ShowNoCandyAlert, "Show NoCandyAlert");
        if (GUILayout.Button("+ Monster React")) AddPresetCue(cuesProp, TrailerCueType.MonsterReact, "Monster Reaction");
        if (GUILayout.Button("+ Wait")) AddPresetCue(cuesProp, TrailerCueType.Wait, "Wait");
        EditorGUILayout.EndHorizontal();
    }

    private void DrawSingleCueCard(SerializedProperty cuesProp, SerializedProperty cueProp, int index, bool isCurrentlyActive)
    {
        SerializedProperty enabledProp = cueProp.FindPropertyRelative("enabled");
        SerializedProperty labelProp = cueProp.FindPropertyRelative("label");
        SerializedProperty typeProp = cueProp.FindPropertyRelative("actionType");
        SerializedProperty waitProp = cueProp.FindPropertyRelative("waitForCompletion");

        TrailerCueType cueType = (TrailerCueType)typeProp.enumValueIndex;
        string displayLabel = string.IsNullOrWhiteSpace(labelProp.stringValue) ? cueType.ToString() : labelProp.stringValue;
        string parallelBadge = waitProp.boolValue ? "" : " [Parallel]";

        Color prevBg = GUI.backgroundColor;
        if (isCurrentlyActive)
        {
            GUI.backgroundColor = new Color(0.75f, 1f, 0.78f);
        }
        else if (!enabledProp.boolValue)
        {
            GUI.backgroundColor = new Color(0.85f, 0.85f, 0.85f);
        }

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        GUI.backgroundColor = prevBg;

        // Card header row
        EditorGUILayout.BeginHorizontal();
        enabledProp.boolValue = EditorGUILayout.Toggle(enabledProp.boolValue, GUILayout.Width(16));

        bool isOpen = cueFoldouts.TryGetValue(index, out bool val) && val;
        string headerTitle = $"{index + 1}. [{cueType}] {displayLabel}{parallelBadge}";
        isOpen = EditorGUILayout.Foldout(isOpen, headerTitle, true, EditorStyles.foldoutHeader);
        cueFoldouts[index] = isOpen;

        EditorGUI.BeginDisabledGroup(index == 0);
        if (GUILayout.Button("^", GUILayout.Width(22)))
        {
            cuesProp.MoveArrayElement(index, index - 1);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
            return;
        }
        EditorGUI.EndDisabledGroup();

        EditorGUI.BeginDisabledGroup(index == cuesProp.arraySize - 1);
        if (GUILayout.Button("v", GUILayout.Width(22)))
        {
            cuesProp.MoveArrayElement(index, index + 1);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
            return;
        }
        EditorGUI.EndDisabledGroup();

        if (GUILayout.Button("X", GUILayout.Width(22)))
        {
            cuesProp.DeleteArrayElementAtIndex(index);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
            return;
        }
        EditorGUILayout.EndHorizontal();

        if (isOpen)
        {
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(labelProp);
            EditorGUILayout.PropertyField(typeProp);
            EditorGUILayout.PropertyField(waitProp);
            EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("delayBefore"));
            EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("delayAfter"));

            EditorGUILayout.Space(4);
            DrawTypeSpecificFields((TrailerAnimDirector)target, cueProp, cueType, index);
            EditorGUI.indentLevel--;
        }

        EditorGUILayout.EndVertical();
    }

    private static void DrawTypeSpecificFields(TrailerAnimDirector director, SerializedProperty cueProp, TrailerCueType cueType, int cueIndex)
    {
        switch (cueType)
        {
            case TrailerCueType.Wait:
                EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("duration"));
                break;

            case TrailerCueType.Dialogue:
            {
                SerializedProperty customBubbleProp = cueProp.FindPropertyRelative("customBubble");
                EditorGUILayout.PropertyField(customBubbleProp, new GUIContent("Custom Bubble (Manual)"));

                TrailerDialogueBubble manualBubble = customBubbleProp.objectReferenceValue as TrailerDialogueBubble;
                if (manualBubble != null)
                {
                    EditorGUILayout.BeginHorizontal();
                    GUILayout.Space(EditorGUI.indentLevel * 15f);
                    if (GUILayout.Button("Select Bubble (Move / Scale)", GUILayout.Height(22)))
                    {
                        Selection.activeGameObject = manualBubble.gameObject;
                        EditorGUIUtility.PingObject(manualBubble.gameObject);
                    }
                    if (manualBubble.dialogueText != null && GUILayout.Button("Select Text (Font Size)", GUILayout.Height(22)))
                    {
                        Selection.activeGameObject = manualBubble.dialogueText.gameObject;
                        EditorGUIUtility.PingObject(manualBubble.dialogueText.gameObject);
                    }
                    EditorGUILayout.EndHorizontal();

                    EditorGUILayout.HelpBox(
                        "Using manual scene bubble. Position, scale, and TextMeshPro font size are controlled directly on the scene object. " +
                        "Leave 'Dialogue Text' empty to use the text already written in the scene.",
                        MessageType.None);
                }
                else
                {
                    EditorGUILayout.BeginHorizontal();
                    GUILayout.Space(EditorGUI.indentLevel * 15f);
                    GUI.backgroundColor = new Color(0.95f, 0.9f, 0.72f);
                    if (GUILayout.Button("+ Create & Link Manual Bubble for This Cue", GUILayout.Height(22)))
                    {
                        CreateAndLinkManualBubbleForCue(director, cueProp, cueIndex);
                    }
                    GUI.backgroundColor = Color.white;
                    EditorGUILayout.EndHorizontal();

                    DrawActorTargetFields(cueProp);
                    EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("bubbleSide"));
                    EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("bubbleOffset"));
                    EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("bubbleScale"));
                }

                EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("dialogueText"));
                EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("typewriterCharsPerSec"));
                SerializedProperty keepProp = cueProp.FindPropertyRelative("keepBubbleVisible");
                EditorGUILayout.PropertyField(keepProp);
                if (!keepProp.boolValue)
                {
                    EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("holdDuration"));
                }
                EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("sfxName"));
                break;
            }

            case TrailerCueType.HideDialogue:
            {
                SerializedProperty hideAll = cueProp.FindPropertyRelative("hideAllBubbles");
                EditorGUILayout.PropertyField(hideAll);
                if (!hideAll.boolValue)
                {
                    SerializedProperty customBubbleProp = cueProp.FindPropertyRelative("customBubble");
                    EditorGUILayout.PropertyField(customBubbleProp, new GUIContent("Custom Bubble (Optional)"));
                    if (customBubbleProp.objectReferenceValue == null)
                    {
                        DrawActorTargetFields(cueProp);
                    }
                }
                break;
            }

            case TrailerCueType.DrawPath:
                EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("pathReference"));
                if (cueProp.FindPropertyRelative("pathReference").objectReferenceValue == null)
                {
                    EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("inlineWaypoints"), true);
                }
                EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("drawDuration"));
                EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("animatePenIcon"));
                if (cueProp.FindPropertyRelative("animatePenIcon").boolValue)
                {
                    EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("penApproachOffset"));
                    EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("penEnterDuration"));
                    EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("penExitDuration"));
                    EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("hidePenAfterDraw"));
                }
                EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("enablePhysicsWhileDrawing"));
                EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("sfxName"));
                break;

            case TrailerCueType.ClearDrawnLines:
                EditorGUILayout.HelpBox("Destroys all lines drawn by TrailerAnimDirector.", MessageType.None);
                break;

            case TrailerCueType.SpawnCandy:
                SerializedProperty candyTypeProp = cueProp.FindPropertyRelative("candyType");
                EditorGUILayout.PropertyField(candyTypeProp);
                if ((TrailerCandyType)candyTypeProp.enumValueIndex == TrailerCandyType.CustomPrefab)
                {
                    EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("customCandyPrefab"));
                }
                EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("spawnMarker"));
                if (cueProp.FindPropertyRelative("spawnMarker").objectReferenceValue == null)
                {
                    EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("spawnPosition"));
                }
                EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("spawnCount"));
                if (cueProp.FindPropertyRelative("spawnCount").intValue > 1)
                {
                    EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("spawnInterval"));
                }
                EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("initialVelocity"));
                EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("initialAngularVelocity"));
                break;

            case TrailerCueType.WaitUntilAllCandiesGone:
                EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("timeout"));
                break;

            case TrailerCueType.ShowNoCandyAlert:
                DrawActorTargetFields(cueProp);
                EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("forceReplayAlertIfVisible"));
                break;

            case TrailerCueType.HideNoCandyAlert:
                DrawActorTargetFields(cueProp);
                break;

            case TrailerCueType.MonsterReact:
                DrawActorTargetFields(cueProp);
                EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("monsterReaction"));
                EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("duration"));
                EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("reactionIntensity"));
                break;

            case TrailerCueType.MoveTransform:
                DrawActorTargetFields(cueProp);
                EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("duration"));
                EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("animatePosition"));
                if (cueProp.FindPropertyRelative("animatePosition").boolValue)
                {
                    EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("positionIsOffset"));
                    EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("targetPosition"));
                }
                EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("animateScale"));
                if (cueProp.FindPropertyRelative("animateScale").boolValue)
                {
                    EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("targetScale"));
                }
                EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("animateRotation"));
                if (cueProp.FindPropertyRelative("animateRotation").boolValue)
                {
                    EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("targetZRotation"));
                }
                break;

            case TrailerCueType.SetObjectActive:
                EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("targetObject"));
                EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("setActiveState"));
                break;

            case TrailerCueType.PlaySFX:
                EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("sfxName"));
                break;

            case TrailerCueType.TriggerUnityEvent:
                EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("onCueExecuted"));
                break;
        }
    }

    private static void DrawActorTargetFields(SerializedProperty cueProp)
    {
        SerializedProperty actorProp = cueProp.FindPropertyRelative("actorTarget");
        EditorGUILayout.PropertyField(actorProp);
        if ((TrailerActorTarget)actorProp.enumValueIndex == TrailerActorTarget.CustomTransform)
        {
            EditorGUILayout.PropertyField(cueProp.FindPropertyRelative("customTarget"));
        }
    }

    private void AddPresetCue(SerializedProperty cuesProp, TrailerCueType type, string label)
    {
        int idx = cuesProp.arraySize;
        cuesProp.InsertArrayElementAtIndex(idx);
        SerializedProperty added = cuesProp.GetArrayElementAtIndex(idx);
        added.FindPropertyRelative("label").stringValue = label;
        added.FindPropertyRelative("enabled").boolValue = true;
        added.FindPropertyRelative("actionType").enumValueIndex = (int)type;
        added.FindPropertyRelative("waitForCompletion").boolValue = true;
        added.FindPropertyRelative("delayBefore").floatValue = 0f;
        added.FindPropertyRelative("delayAfter").floatValue = 0f;
        cueFoldouts[idx] = true;
    }

    private static void ApplyStagePreview(TrailerAnimDirector director, bool hideHud)
    {
        if (director == null) return;
        Undo.RecordObject(director, "Toggle Clean Stage Preview");
        director.hideGameplayHUD = hideHud;
        director.SetGameplayHudVisible(!hideHud);

        Camera cam = Camera.main;
        if (cam != null)
        {
            Undo.RecordObject(cam.transform, "Update Camera Preview Position");
            Undo.RecordObject(cam, "Update Camera Preview Size");
            if (hideHud && director.overrideCameraInCleanMode)
            {
                cam.transform.position = director.cleanCameraPosition;
                cam.orthographicSize = director.cleanCameraOrthoSize;
            }
            else
            {
                cam.transform.position = new Vector3(InGameUILayoutSetup.TargetCameraOffsetX, 0f, -10f);
                cam.orthographicSize = InGameUILayoutSetup.TargetCameraOrthoSize;
            }
        }

        EditorUtility.SetDirty(director);
        if (!Application.isPlaying)
        {
            EditorSceneManager.MarkSceneDirty(director.gameObject.scene);
        }
    }

    private static void CreateChildTrailerPath(TrailerAnimDirector director)
    {
        Transform pathsRoot = director.transform.Find("Paths");
        if (pathsRoot == null)
        {
            GameObject pathsObj = new GameObject("Paths");
            pathsObj.transform.SetParent(director.transform, false);
            Undo.RegisterCreatedObjectUndo(pathsObj, "Create Paths Container");
            pathsRoot = pathsObj.transform;
        }

        GameObject pathObj = new GameObject($"TrailerPath_{pathsRoot.childCount + 1}");
        pathObj.transform.SetParent(pathsRoot, false);
        pathObj.AddComponent<TrailerPath>();
        Undo.RegisterCreatedObjectUndo(pathObj, "Create TrailerPath");
        Selection.activeGameObject = pathObj;
    }

    private static void CreateAndLinkManualBubbleForCue(TrailerAnimDirector director, SerializedProperty cueProp, int cueIndex)
    {
        if (director == null || cueProp == null) return;

        TrailerActorTarget actor = (TrailerActorTarget)cueProp.FindPropertyRelative("actorTarget").enumValueIndex;
        Transform customTf = cueProp.FindPropertyRelative("customTarget").objectReferenceValue as Transform;
        SpeechBubbleDirection side = (SpeechBubbleDirection)cueProp.FindPropertyRelative("bubbleSide").enumValueIndex;
        Vector2 offset = cueProp.FindPropertyRelative("bubbleOffset").vector2Value;
        float scaleMul = Mathf.Max(0.1f, cueProp.FindPropertyRelative("bubbleScale").floatValue);
        string text = cueProp.FindPropertyRelative("dialogueText").stringValue;
        string label = cueProp.FindPropertyRelative("label").stringValue;

        Vector3 basePos = Vector3.zero;
        if (actor == TrailerActorTarget.PinkMonster && director.pinkMonster != null)
            basePos = director.pinkMonster.transform.position;
        else if (actor == TrailerActorTarget.BlueMonster && director.blueMonster != null)
            basePos = director.blueMonster.transform.position;
        else if (actor == TrailerActorTarget.CustomTransform && customTf != null)
            basePos = customTf.position;

        Vector3 worldPos = new Vector3(basePos.x + offset.x, basePos.y + offset.y, 0f);
        string safeName = string.IsNullOrWhiteSpace(label) ? $"DialogueBubble_{cueIndex + 1}" : $"Bubble_{cueIndex + 1}_{label}";
        if (safeName.Length > 36) safeName = safeName.Substring(0, 36);

        TrailerDialogueBubble created = TrailerAnimSceneBuilder.CreateManualDialogueBubble(
            director,
            safeName,
            side,
            worldPos,
            string.IsNullOrEmpty(text) ? "Hello!" : text,
            scaleMul);

        if (created != null)
        {
            cueProp.FindPropertyRelative("customBubble").objectReferenceValue = created;
            cueProp.serializedObject.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(director.gameObject.scene);
            Selection.activeGameObject = created.gameObject;
        }
    }

    private void ConvertAllDialogueCuesToManual(TrailerAnimDirector director)
    {
        if (director == null) return;
        SerializedProperty cuesProp = serializedObject.FindProperty("cues");
        if (cuesProp == null) return;

        int converted = 0;
        for (int i = 0; i < cuesProp.arraySize; i++)
        {
            SerializedProperty cueProp = cuesProp.GetArrayElementAtIndex(i);
            TrailerCueType type = (TrailerCueType)cueProp.FindPropertyRelative("actionType").enumValueIndex;
            if (type != TrailerCueType.Dialogue) continue;

            SerializedProperty bubbleProp = cueProp.FindPropertyRelative("customBubble");
            if (bubbleProp.objectReferenceValue != null) continue;

            CreateAndLinkManualBubbleForCue(director, cueProp, i);
            converted++;
        }

        if (converted > 0)
        {
            Debug.Log($"[TrailerAnimDirector] Converted {converted} Dialogue cue(s) to manual scene bubbles under TrailerDirector/DialogueBubbles.");
        }
        else
        {
            Debug.Log("[TrailerAnimDirector] All Dialogue cues already use manual scene bubbles.");
        }
    }
}

/// <summary>
/// Scene setup utility that configures Assets/Scenes/IngameAnim.unity with TrailerAnimDirector
/// and the Hungry Monsters test trailer animation.
/// </summary>
public static class TrailerAnimSceneBuilder
{
    public const string IngameAnimScenePath = "Assets/Scenes/IngameAnim.unity";
    private const string LeftTailBubblePath = "Assets/Image/Trailer/dialogue_bubble_left_tail.png";
    private const string RightTailBubblePath = "Assets/Image/Trailer/dialogue_bubble_right_tail.png";
    private const string HandwrittenFontPath = "Assets/Font/FeedMeFont-Regular SDF.asset";

    [MenuItem("Tools/Trailer Animation/Create Manual Dialogue Bubble")]
    public static void CreateManualDialogueBubbleMenu()
    {
        TrailerAnimDirector director = Object.FindAnyObjectByType<TrailerAnimDirector>(FindObjectsInactive.Include);
        TrailerDialogueBubble bubble = CreateManualDialogueBubble(
            director,
            "DialogueBubble_Manual",
            SpeechBubbleDirection.RightOfMonster,
            Vector3.zero,
            "Hello!");
        if (bubble != null)
        {
            Selection.activeGameObject = bubble.gameObject;
        }
    }

    /// <summary>
    /// Creates a manually-editable TrailerDialogueBubble GameObject in the scene under
    /// TrailerDirector/DialogueBubbles (or scene root if no director exists).
    /// </summary>
    public static TrailerDialogueBubble CreateManualDialogueBubble(
        TrailerAnimDirector director,
        string objectName,
        SpeechBubbleDirection side,
        Vector3 worldPosition,
        string initialText = "Hello!",
        float scaleMultiplier = 1f)
    {
        EnsureSpriteImportSettings(LeftTailBubblePath);
        EnsureSpriteImportSettings(RightTailBubblePath);

        Sprite leftTail = director != null && director.dialogueBubbleLeftTailSprite != null
            ? director.dialogueBubbleLeftTailSprite
            : LoadFirstSpriteAtPath(LeftTailBubblePath);
        Sprite rightTail = director != null && director.dialogueBubbleRightTailSprite != null
            ? director.dialogueBubbleRightTailSprite
            : LoadFirstSpriteAtPath(RightTailBubblePath);
        TMP_FontAsset font = director != null && director.dialogueFont != null
            ? director.dialogueFont
            : AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(HandwrittenFontPath);

        Material spriteMat = null;
        Monster sampleMonster = director != null
            ? (director.pinkMonster != null ? director.pinkMonster : director.blueMonster)
            : Object.FindAnyObjectByType<Monster>();
        if (sampleMonster != null)
        {
            SpriteRenderer sr = sampleMonster.GetComponent<SpriteRenderer>();
            if (sr != null) spriteMat = sr.sharedMaterial;
        }

        Transform parent = null;
        if (director != null)
        {
            parent = FindOrCreateChild(director.transform, "DialogueBubbles");
        }

        GameObject bubbleObj = new GameObject(string.IsNullOrWhiteSpace(objectName) ? "DialogueBubble_Manual" : objectName);
        if (parent != null)
        {
            bubbleObj.transform.SetParent(parent, false);
        }
        Undo.RegisterCreatedObjectUndo(bubbleObj, "Create Manual Dialogue Bubble");

        TrailerDialogueBubble bubble = bubbleObj.AddComponent<TrailerDialogueBubble>();
        bubble.preserveSceneLayout = true;
        bubble.hideOnPlayStart = true;
        bubble.leftTailSprite = leftTail;
        bubble.rightTailSprite = rightTail;
        bubble.fontAsset = font;
        bubble.EnsureVisualHierarchy(spriteMat, enableAutoSize: false);
        bubble.ApplySidePreset(side);

        float safeScale = Mathf.Max(0.1f, scaleMultiplier);
        bubble.transform.position = worldPosition;
        bubble.transform.localScale = new Vector3(bubble.baseScale.x * safeScale, bubble.baseScale.y * safeScale, 1f);

        if (bubble.dialogueText != null)
        {
            bubble.dialogueText.text = initialText ?? string.Empty;
            bubble.dialogueText.enableAutoSizing = false;
            bubble.dialogueText.fontSize = 11.5f;
            EditorUtility.SetDirty(bubble.dialogueText);
        }

        EditorUtility.SetDirty(bubble);
        if (!Application.isPlaying)
        {
            EditorSceneManager.MarkSceneDirty(bubbleObj.scene);
        }
        return bubble;
    }

    [MenuItem("Tools/Trailer Animation/Setup Test Animation in IngameAnim")]
    public static void SetupTestAnimationInIngameAnim()
    {
        if (!File.Exists(IngameAnimScenePath))
        {
            Debug.LogError($"[TrailerAnimSceneBuilder] Scene not found at '{IngameAnimScenePath}'.");
            return;
        }

        EnsureSpriteImportSettings(LeftTailBubblePath);
        EnsureSpriteImportSettings(RightTailBubblePath);
        AssetDatabase.Refresh();

        Scene activeScene = SceneManager.GetActiveScene();
        bool alreadyOpen = string.Equals(activeScene.path, IngameAnimScenePath, System.StringComparison.OrdinalIgnoreCase);

        if (!alreadyOpen && !Application.isBatchMode)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }
        }

        if (!alreadyOpen)
        {
            EditorSceneManager.OpenScene(IngameAnimScenePath, OpenSceneMode.Single);
        }

        ConfigureActiveSceneWithTestAnimation();

        Scene current = SceneManager.GetActiveScene();
        EditorSceneManager.SaveScene(current);
        AssetDatabase.SaveAssets();
        Debug.Log("[TrailerAnimSceneBuilder] Configured and saved Assets/Scenes/IngameAnim.unity with TrailerAnimDirector & Hungry Monsters test animation.");
    }

    public static void ConfigureActiveSceneWithTestAnimation()
    {
        EnsureSpriteImportSettings(LeftTailBubblePath);
        EnsureSpriteImportSettings(RightTailBubblePath);

        // 1. Prevent LevelEditorManager from overwriting the scene with a LevelData asset on Play
        LevelEditorManager editorManager = Object.FindAnyObjectByType<LevelEditorManager>(FindObjectsInactive.Include);
        if (editorManager != null)
        {
            Undo.RecordObject(editorManager, "Disable Auto Level Load in IngameAnim");
            editorManager.loadTargetLevelOnPlayInEditor = false;
            EditorUtility.SetDirty(editorManager);
        }

        // 2. Find or create Blue and Pink monsters and place them matching the storyboard diagram
        LevelDatabase db = LevelDatabase.Instance;
        Monster blueMonster = null;
        Monster pinkMonster = null;

        Monster[] existingMonsters = Object.FindObjectsByType<Monster>(FindObjectsInactive.Include);
        foreach (Monster m in existingMonsters)
        {
            if (m == null) continue;
            if (m.targetColorTag == "BlueCandy" && blueMonster == null)
            {
                blueMonster = m;
            }
            else if (m.targetColorTag != "BlueCandy" && pinkMonster == null)
            {
                pinkMonster = m;
            }
        }

        if (blueMonster == null && db != null && db.blueMonsterGroupPrefab != null)
        {
            GameObject group = (GameObject)PrefabUtility.InstantiatePrefab(db.blueMonsterGroupPrefab);
            group.name = "MonsterGroup_Blue";
            blueMonster = group.GetComponentInChildren<Monster>(true);
        }
        if (pinkMonster == null && db != null && db.pinkMonsterGroupPrefab != null)
        {
            GameObject group = (GameObject)PrefabUtility.InstantiatePrefab(db.pinkMonsterGroupPrefab);
            group.name = "MonsterGroup_Pink";
            pinkMonster = group.GetComponentInChildren<Monster>(true);
        }

        PositionMonsterGroup(blueMonster, new Vector3(-2.6f, -3.1f, 0f), SpeechBubbleDirection.LeftOfMonster, targetAmount: 3);
        PositionMonsterGroup(pinkMonster, new Vector3(0.4f, -3.1f, 0f), SpeechBubbleDirection.RightOfMonster, targetAmount: 3);

        // 3. Find or create TrailerDirector GameObject
        TrailerAnimDirector director = Object.FindAnyObjectByType<TrailerAnimDirector>(FindObjectsInactive.Include);
        if (director == null)
        {
            GameObject directorObj = new GameObject("TrailerDirector");
            Undo.RegisterCreatedObjectUndo(directorObj, "Create TrailerDirector");
            director = directorObj.AddComponent<TrailerAnimDirector>();
        }
        else
        {
            Undo.RecordObject(director, "Configure TrailerDirector");
        }

        // 4. Wire actors, prefabs, and assets
        DrawManager drawManager = Object.FindAnyObjectByType<DrawManager>(FindObjectsInactive.Include);
        director.autoPlayOnStart = true;
        director.initialStartDelay = 0.35f;
        director.disableGameplayInput = true;
        director.hideGameplayHUD = true;
        director.overrideCameraInCleanMode = true;
        director.cleanCameraPosition = new Vector3(0f, 0f, -10f);
        director.cleanCameraOrthoSize = 5.2f;
        director.hideMonsterOrderBubbles = true;
        director.preserveMonsterPhysicsBehavior = true;

        director.pinkMonster = pinkMonster;
        director.blueMonster = blueMonster;

        if (drawManager != null)
        {
            director.linePrefab = drawManager.linePrefab;
            director.penCursorObject = drawManager.customPenCursor;
            director.penCursorOffset = drawManager.cursorOffset;
        }
        if (db != null)
        {
            director.blueCandyPrefab = db.blueCandyPrefab;
            director.pinkCandyPrefab = db.pinkCandyPrefab;
        }

        director.dialogueBubbleLeftTailSprite = LoadFirstSpriteAtPath(LeftTailBubblePath);
        director.dialogueBubbleRightTailSprite = LoadFirstSpriteAtPath(RightTailBubblePath);
        director.dialogueFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(HandwrittenFontPath);

        // 5. Create/update ramp TrailerPath matching the sketch
        Transform pathsContainer = FindOrCreateChild(director.transform, "Paths");
        Transform rampTf = FindOrCreateChild(pathsContainer, "CandyRampPath");
        rampTf.localPosition = Vector3.zero;
        TrailerPath rampPath = rampTf.GetComponent<TrailerPath>();
        if (rampPath == null) rampPath = rampTf.gameObject.AddComponent<TrailerPath>();

        rampPath.useSmoothCurve = true;
        rampPath.subdivisionsPerSegment = 16;
        rampPath.controlPoints = new List<Vector2>
        {
            new Vector2(5.75f, 0.35f),
            new Vector2(5.05f, -0.75f),
            new Vector2(4.10f, -1.42f),
            new Vector2(2.75f, -1.80f),
            new Vector2(1.35f, -1.98f)
        };
        EditorUtility.SetDirty(rampPath);

        // 6. Create/update BlueCandyDropPoint marker just above the top edge of the camera
        Transform markersContainer = FindOrCreateChild(director.transform, "Markers");
        Transform dropMarker = FindOrCreateChild(markersContainer, "BlueCandyDropPoint");
        dropMarker.position = new Vector3(4.8f, 5.8f, 0f);

        // 7. Build the test story cue sequence:
        //    pink: I'm hungry :(
        //    blue: Me too...
        //    "a pen automatically draw a path"
        //    "a blue candy falling and rolling into pink's mouth"
        //    "show NoCandyAlert above blue's head"
        //    blue: Hey, that's mine >:(
        director.cues = new List<TrailerCue>
        {
            new TrailerCue
            {
                label = "Pink: I'm hungry :(",
                enabled = true,
                actionType = TrailerCueType.Dialogue,
                waitForCompletion = true,
                delayBefore = 0.1f,
                delayAfter = 0.65f,
                actorTarget = TrailerActorTarget.PinkMonster,
                dialogueText = "I'm hungry :(",
                bubbleSide = SpeechBubbleDirection.RightOfMonster,
                bubbleOffset = new Vector2(1.9f, 2.25f),
                bubbleScale = 1.0f,
                typewriterCharsPerSec = 26f,
                keepBubbleVisible = true,
                sfxName = "notification"
            },
            new TrailerCue
            {
                label = "Blue: Me too...",
                enabled = true,
                actionType = TrailerCueType.Dialogue,
                waitForCompletion = true,
                delayBefore = 0f,
                delayAfter = 1.1f,
                actorTarget = TrailerActorTarget.BlueMonster,
                dialogueText = "Me too...",
                bubbleSide = SpeechBubbleDirection.LeftOfMonster,
                bubbleOffset = new Vector2(-1.9f, 2.25f),
                bubbleScale = 1.0f,
                typewriterCharsPerSec = 22f,
                keepBubbleVisible = true,
                sfxName = "notification"
            },
            new TrailerCue
            {
                label = "Hide opening dialogue",
                enabled = true,
                actionType = TrailerCueType.HideDialogue,
                waitForCompletion = true,
                delayBefore = 0f,
                delayAfter = 0.25f,
                hideAllBubbles = true
            },
            new TrailerCue
            {
                label = "Pen draws curved ramp",
                enabled = true,
                actionType = TrailerCueType.DrawPath,
                waitForCompletion = true,
                delayBefore = 0f,
                delayAfter = 0.25f,
                pathReference = rampPath,
                drawDuration = 1.15f,
                animatePenIcon = true,
                penApproachOffset = new Vector2(1.4f, 0.9f),
                penEnterDuration = 0.28f,
                penExitDuration = 0.22f,
                hidePenAfterDraw = true,
                enablePhysicsWhileDrawing = true,
                sfxName = "swoosh1"
            },
            new TrailerCue
            {
                label = "Drop blue candy from top",
                enabled = true,
                actionType = TrailerCueType.SpawnCandy,
                waitForCompletion = true,
                delayBefore = 0f,
                delayAfter = 0f,
                candyType = TrailerCandyType.BlueCandy,
                spawnMarker = dropMarker,
                spawnPosition = dropMarker.position,
                spawnCount = 1,
                initialVelocity = Vector2.zero
            },
            new TrailerCue
            {
                label = "Wait for candy to roll into Pink's mouth",
                enabled = true,
                actionType = TrailerCueType.WaitUntilAllCandiesGone,
                waitForCompletion = true,
                timeout = 8.0f,
                delayBefore = 0f,
                delayAfter = 0.05f
            },
            new TrailerCue
            {
                label = "Show NoCandyAlert above Blue",
                enabled = true,
                actionType = TrailerCueType.ShowNoCandyAlert,
                waitForCompletion = true,
                actorTarget = TrailerActorTarget.BlueMonster,
                forceReplayAlertIfVisible = false,
                delayBefore = 0f,
                delayAfter = 0.6f
            },
            new TrailerCue
            {
                label = "Blue angry hop/shake",
                enabled = true,
                actionType = TrailerCueType.MonsterReact,
                waitForCompletion = false,
                actorTarget = TrailerActorTarget.BlueMonster,
                monsterReaction = TrailerMonsterReaction.AngryShake,
                duration = 0.45f,
                reactionIntensity = 1.0f
            },
            new TrailerCue
            {
                label = "Blue: Hey, that's mine >:(",
                enabled = true,
                actionType = TrailerCueType.Dialogue,
                waitForCompletion = true,
                delayBefore = 0f,
                delayAfter = 0.5f,
                actorTarget = TrailerActorTarget.BlueMonster,
                dialogueText = "Hey, that's mine >:(",
                bubbleSide = SpeechBubbleDirection.LeftOfMonster,
                bubbleOffset = new Vector2(-2.1f, 2.35f),
                bubbleScale = 1.05f,
                typewriterCharsPerSec = 34f,
                keepBubbleVisible = true,
                sfxName = "notification"
            }
        };

        // 8. Apply clean trailer stage preview in Edit Mode
        director.SetGameplayHudVisible(false);
        if (director.penCursorObject != null)
        {
            director.penCursorObject.SetActive(false);
        }

        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            mainCam.transform.position = director.cleanCameraPosition;
            mainCam.orthographicSize = director.cleanCameraOrthoSize;
            EditorUtility.SetDirty(mainCam);
        }

        EditorUtility.SetDirty(director);
        EditorSceneManager.MarkSceneDirty(director.gameObject.scene);
        Selection.activeGameObject = director.gameObject;
    }

    private static void PositionMonsterGroup(Monster monster, Vector3 worldPos, SpeechBubbleDirection side, int targetAmount)
    {
        if (monster == null) return;

        Transform groupRoot = monster.transform.parent != null ? monster.transform.parent : monster.transform;
        groupRoot.position = worldPos;
        monster.transform.localPosition = Vector3.zero;
        monster.targetAmount = targetAmount;
        monster.speechBubbleSide = side;
        monster.HideSpeechBubble();

        if (monster.noCandyAlert != null)
        {
            monster.noCandyAlert.SetActive(false);
        }

        EditorUtility.SetDirty(groupRoot);
        EditorUtility.SetDirty(monster);
    }

    private static Transform FindOrCreateChild(Transform parent, string name)
    {
        Transform existing = parent.Find(name);
        if (existing != null) return existing;

        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Undo.RegisterCreatedObjectUndo(go, "Create " + name);
        return go.transform;
    }

    private static void EnsureSpriteImportSettings(string assetPath)
    {
        if (!File.Exists(assetPath)) return;
        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);

        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer == null) return;

        bool changed = false;
        if (importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            changed = true;
        }
        if (importer.spriteImportMode != SpriteImportMode.Single)
        {
            importer.spriteImportMode = SpriteImportMode.Single;
            changed = true;
        }
        if (Mathf.Abs(importer.spritePixelsPerUnit - 100f) > 0.01f)
        {
            importer.spritePixelsPerUnit = 100f;
            changed = true;
        }
        if (!importer.alphaIsTransparency)
        {
            importer.alphaIsTransparency = true;
            changed = true;
        }

        if (changed)
        {
            importer.SaveAndReimport();
        }
    }

    private static Sprite LoadFirstSpriteAtPath(string assetPath)
    {
        Sprite direct = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        if (direct != null) return direct;

        Object[] all = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        foreach (Object obj in all)
        {
            if (obj is Sprite sprite) return sprite;
        }
        return null;
    }
}
