using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Optional interface for complex custom obstacle scripts that need custom serialization
/// beyond standard Inspector primitive/struct fields (e.g., waypoint lists or custom nested data).
/// </summary>
public interface ILevelObstacleConfigurable
{
    /// <summary>
    /// Exports custom per-level configuration data as a JSON string.
    /// </summary>
    string ExportObstacleData();

    /// <summary>
    /// Restores custom per-level configuration data from a JSON string when the level loads.
    /// </summary>
    void ImportObstacleData(string jsonData);
}

/// <summary>
/// Attach this component to any obstacle, gimmick, or platform in the LevelEditor scene
/// so that LevelEditorManager exports its prefab reference, transform, and per-level script overrides into LevelData.
/// </summary>
public class LevelObstacle : MonoBehaviour
{
    [Tooltip("Reference to the source prefab used to spawn this obstacle at runtime. Auto-detected if this object is a Prefab instance.")]
    public GameObject sourcePrefab;

    [Tooltip("Optional obstacle identifier used for fallback lookup in LevelDatabase.")]
    public string obstacleId;
    void Start()
    {
        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr != null && sr.sprite != null &&
            sr.sprite.name.StartsWith("text_", System.StringComparison.OrdinalIgnoreCase))
        {
            if (GetComponent<PopInEffect>() == null)
            {
                gameObject.AddComponent<PopInEffect>(); // sprite: adding pop in.
            }
        }
    }

    /// <summary>
    /// Returns true if this LevelObstacle is nested beneath another ancestor LevelObstacle
    /// (for example, a board prefab embedded inside a composite obstacle like SliderSystem_Board).
    /// Nested obstacles belong to their parent prefab and must not be exported, cleared, or clamped independently.
    /// </summary>
    public bool IsNestedObstacle()
    {
        return transform.parent != null &&
               transform.parent.GetComponentInParent<LevelObstacle>(true) != null;
    }

    /// <summary>
    /// Returns the outermost ancestor LevelObstacle that owns this obstacle (or this component if already top-level).
    /// </summary>
    public LevelObstacle GetRootObstacle()
    {
        LevelObstacle root = this;
        Transform current = transform.parent;
        while (current != null)
        {
            LevelObstacle parentObs = current.GetComponent<LevelObstacle>();
            if (parentObs != null)
            {
                root = parentObs;
            }
            current = current.parent;
        }
        return root;
    }

    /// <summary>
    /// Resolves the prefab asset backing this obstacle (explicit persistent sourcePrefab, Editor prefab link, or LevelDatabase lookup).
    /// Rejects non-persistent scene-instance references (such as self-references remapped by Unity from prefab assets).
    /// </summary>
    public GameObject ResolveSourcePrefab(LevelDatabase db = null)
    {
        if (sourcePrefab != null && sourcePrefab != gameObject)
        {
#if UNITY_EDITOR
            if (EditorUtility.IsPersistent(sourcePrefab))
            {
                return sourcePrefab;
            }
#else
            if (!sourcePrefab.scene.IsValid())
            {
                return sourcePrefab;
            }
#endif
        }

#if UNITY_EDITOR
        if (PrefabUtility.IsPartOfPrefabInstance(gameObject))
        {
            GameObject prefabAsset = PrefabUtility.GetCorrespondingObjectFromSource(gameObject);
            if (prefabAsset != null && EditorUtility.IsPersistent(prefabAsset))
            {
                return prefabAsset;
            }

            prefabAsset = PrefabUtility.GetCorrespondingObjectFromOriginalSource(gameObject);
            if (prefabAsset != null && EditorUtility.IsPersistent(prefabAsset))
            {
                return prefabAsset;
            }
        }
#endif

        LevelDatabase targetDb = db != null ? db : LevelDatabase.Instance;
        if (targetDb != null && !string.IsNullOrEmpty(obstacleId))
        {
            return targetDb.GetObstaclePrefabById(obstacleId);
        }

        return null;
    }

    /// <summary>
    /// Returns true if this obstacle has custom MonoBehaviour scripts, child objects, or components
    /// beyond a basic SpriteRenderer + BoxCollider2D (meaning it should be saved as a Prefab).
    /// </summary>
    public bool HasCustomLogicOrChildren()
    {
        if (transform.childCount > 0)
        {
            return true;
        }

        MonoBehaviour[] behaviours = GetComponents<MonoBehaviour>();
        foreach (MonoBehaviour mb in behaviours)
        {
            if (IsTrackableCustomScript(mb))
            {
                return true;
            }
        }

        // Check for extra physics or collider components that fallback sprite-spawning does not recreate
        Component[] components = GetComponents<Component>();
        foreach (Component comp in components)
        {
            if (comp == null ||
                comp is Transform ||
                comp is SpriteRenderer ||
                comp is BoxCollider2D ||
                comp is LevelObstacle)
            {
                continue;
            }
            return true;
        }

        return false;
    }

    /// <summary>
    /// Captures all serialized field overrides on custom scripts that differ from the source prefab defaults.
    /// </summary>
    public List<ObstacleParamOverride> CaptureParamOverrides(GameObject prefabAsset)
    {
        List<ObstacleParamOverride> overrides = new List<ObstacleParamOverride>();
        if (prefabAsset == null)
        {
            return overrides;
        }

        CaptureOverridesRecursive(transform, prefabAsset.transform, "", overrides);
        return overrides;
    }

    /// <summary>
    /// Applies saved per-level parameter overrides onto this obstacle's custom scripts.
    /// </summary>
    public void ApplyParamOverrides(List<ObstacleParamOverride> overrides)
    {
        if (overrides == null || overrides.Count == 0)
        {
            return;
        }

        foreach (ObstacleParamOverride entry in overrides)
        {
            if (entry == null || string.IsNullOrEmpty(entry.componentType) || string.IsNullOrEmpty(entry.fieldName))
            {
                continue;
            }

            Transform targetTransform = string.IsNullOrEmpty(entry.childPath)
                ? transform
                : transform.Find(entry.childPath);
            if (targetTransform == null) continue;

            MonoBehaviour targetComp = FindMatchingComponent(targetTransform, entry.componentType, entry.componentIndex);
            if (targetComp == null) continue;

            FieldInfo field = FindSerializedField(targetComp.GetType(), entry.fieldName);
            if (field == null) continue;

            if (TryReadOverrideValue(entry, field.FieldType, out object value))
            {
                field.SetValue(targetComp, value);
#if UNITY_EDITOR
                if (!Application.isPlaying)
                {
                    PrefabUtility.RecordPrefabInstancePropertyModifications(targetComp);
                    EditorUtility.SetDirty(targetComp);
                }
#endif
            }
        }
    }

    /// <summary>
    /// Captures custom JSON payloads from any component implementing ILevelObstacleConfigurable on this obstacle.
    /// </summary>
    public List<ObstacleCustomComponentData> CaptureCustomComponentData()
    {
        List<ObstacleCustomComponentData> results = new List<ObstacleCustomComponentData>();
        CaptureCustomDataRecursive(transform, "", results);
        return results;
    }

    /// <summary>
    /// Applies saved custom JSON payloads onto components implementing ILevelObstacleConfigurable.
    /// </summary>
    public void ApplyCustomComponentData(List<ObstacleCustomComponentData> dataList)
    {
        if (dataList == null || dataList.Count == 0)
        {
            return;
        }

        foreach (ObstacleCustomComponentData entry in dataList)
        {
            if (entry == null || string.IsNullOrEmpty(entry.componentType))
            {
                continue;
            }

            Transform targetTransform = string.IsNullOrEmpty(entry.childPath)
                ? transform
                : transform.Find(entry.childPath);
            if (targetTransform == null) continue;

            MonoBehaviour targetComp = FindMatchingComponent(targetTransform, entry.componentType, entry.componentIndex);
            if (targetComp is ILevelObstacleConfigurable configurable)
            {
                configurable.ImportObstacleData(entry.jsonData);
#if UNITY_EDITOR
                if (!Application.isPlaying)
                {
                    PrefabUtility.RecordPrefabInstancePropertyModifications(targetComp);
                    EditorUtility.SetDirty(targetComp);
                }
#endif
            }
        }
    }

    // =====================================================================
    // Internal Reflection & Hierarchy Helpers
    // =====================================================================

    public static bool IsTrackableCustomScript(MonoBehaviour mb)
    {
        if (mb == null || mb is LevelObstacle)
        {
            return false;
        }

        string ns = mb.GetType().Namespace;
        if (!string.IsNullOrEmpty(ns) &&
            (ns.StartsWith("UnityEngine", StringComparison.Ordinal) ||
             ns.StartsWith("TMPro", StringComparison.Ordinal)))
        {
            return false;
        }

        return true;
    }

    private static void CaptureOverridesRecursive(
        Transform instanceTransform,
        Transform prefabTransform,
        string relativePath,
        List<ObstacleParamOverride> overrides)
    {
        if (instanceTransform == null || prefabTransform == null)
        {
            return;
        }

        MonoBehaviour[] instanceBehaviours = instanceTransform.GetComponents<MonoBehaviour>();
        Dictionary<Type, int> typeCounters = new Dictionary<Type, int>();

        foreach (MonoBehaviour instComp in instanceBehaviours)
        {
            if (!IsTrackableCustomScript(instComp)) continue;

            Type compType = instComp.GetType();
            if (!typeCounters.TryGetValue(compType, out int compIndex))
            {
                compIndex = 0;
            }
            typeCounters[compType] = compIndex + 1;

            MonoBehaviour prefabComp = FindMatchingComponent(prefabTransform, compType.FullName, compIndex);
            if (prefabComp == null) continue;

            foreach (FieldInfo field in GetSerializedFields(compType))
            {
                object instVal = field.GetValue(instComp);
                object prefabVal = field.GetValue(prefabComp);

                if (TryBuildParamOverride(
                    relativePath,
                    compType.FullName,
                    compIndex,
                    field,
                    instVal,
                    prefabVal,
                    out ObstacleParamOverride paramOverride))
                {
                    overrides.Add(paramOverride);
                }
            }
        }

        // Recurse into matching child transforms
        for (int i = 0; i < instanceTransform.childCount; i++)
        {
            Transform instChild = instanceTransform.GetChild(i);
            Transform prefabChild = prefabTransform.Find(instChild.name);
            if (prefabChild == null) continue;

            string childPath = string.IsNullOrEmpty(relativePath)
                ? instChild.name
                : $"{relativePath}/{instChild.name}";
            CaptureOverridesRecursive(instChild, prefabChild, childPath, overrides);
        }
    }

    private static void CaptureCustomDataRecursive(
        Transform current,
        string relativePath,
        List<ObstacleCustomComponentData> results)
    {
        if (current == null) return;

        MonoBehaviour[] behaviours = current.GetComponents<MonoBehaviour>();
        Dictionary<Type, int> typeCounters = new Dictionary<Type, int>();

        foreach (MonoBehaviour mb in behaviours)
        {
            if (mb == null) continue;
            Type compType = mb.GetType();
            if (!typeCounters.TryGetValue(compType, out int compIndex))
            {
                compIndex = 0;
            }
            typeCounters[compType] = compIndex + 1;

            if (mb is ILevelObstacleConfigurable configurable)
            {
                results.Add(new ObstacleCustomComponentData
                {
                    childPath = relativePath,
                    componentType = compType.FullName,
                    componentIndex = compIndex,
                    jsonData = configurable.ExportObstacleData()
                });
            }
        }

        for (int i = 0; i < current.childCount; i++)
        {
            Transform child = current.GetChild(i);
            string childPath = string.IsNullOrEmpty(relativePath)
                ? child.name
                : $"{relativePath}/{child.name}";
            CaptureCustomDataRecursive(child, childPath, results);
        }
    }

    private static MonoBehaviour FindMatchingComponent(Transform target, string componentTypeName, int targetIndex)
    {
        if (target == null || string.IsNullOrEmpty(componentTypeName)) return null;

        MonoBehaviour[] behaviours = target.GetComponents<MonoBehaviour>();
        int matchCount = 0;
        foreach (MonoBehaviour mb in behaviours)
        {
            if (mb == null) continue;
            Type t = mb.GetType();
            if (t.FullName == componentTypeName || t.Name == componentTypeName)
            {
                if (matchCount == targetIndex)
                {
                    return mb;
                }
                matchCount++;
            }
        }
        return null;
    }

    private static List<FieldInfo> GetSerializedFields(Type type)
    {
        List<FieldInfo> fields = new List<FieldInfo>();
        HashSet<string> seenNames = new HashSet<string>();

        Type current = type;
        while (current != null && current != typeof(MonoBehaviour) && current != typeof(object))
        {
            FieldInfo[] declared = current.GetFields(
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);

            foreach (FieldInfo f in declared)
            {
                if (f.IsStatic || f.IsInitOnly) continue;
                if (seenNames.Contains(f.Name)) continue;

                bool isUnitySerialized =
                    (f.IsPublic && !f.IsDefined(typeof(NonSerializedAttribute), false)) ||
                    (!f.IsPublic && f.IsDefined(typeof(SerializeField), false));

                if (isUnitySerialized)
                {
                    seenNames.Add(f.Name);
                    fields.Add(f);
                }
            }

            current = current.BaseType;
        }

        return fields;
    }

    private static FieldInfo FindSerializedField(Type type, string fieldName)
    {
        Type current = type;
        while (current != null && current != typeof(MonoBehaviour) && current != typeof(object))
        {
            FieldInfo f = current.GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (f != null) return f;
            current = current.BaseType;
        }
        return null;
    }

    private static bool TryBuildParamOverride(
        string childPath,
        string componentType,
        int componentIndex,
        FieldInfo field,
        object instVal,
        object prefabVal,
        out ObstacleParamOverride result)
    {
        result = null;
        Type ft = field.FieldType;

        if (ft == typeof(int))
        {
            int a = (int)instVal;
            int b = (int)prefabVal;
            if (a == b) return false;
            result = CreateBaseOverride(childPath, componentType, componentIndex, field.Name, ObstacleParamValueType.Int);
            result.intValue = a;
            return true;
        }

        if (ft == typeof(float))
        {
            float a = (float)instVal;
            float b = (float)prefabVal;
            if (Mathf.Approximately(a, b)) return false;
            result = CreateBaseOverride(childPath, componentType, componentIndex, field.Name, ObstacleParamValueType.Float);
            result.floatValue = a;
            return true;
        }

        if (ft == typeof(bool))
        {
            bool a = (bool)instVal;
            bool b = (bool)prefabVal;
            if (a == b) return false;
            result = CreateBaseOverride(childPath, componentType, componentIndex, field.Name, ObstacleParamValueType.Bool);
            result.boolValue = a;
            return true;
        }

        if (ft == typeof(string))
        {
            string a = (string)instVal ?? string.Empty;
            string b = (string)prefabVal ?? string.Empty;
            if (a == b) return false;
            result = CreateBaseOverride(childPath, componentType, componentIndex, field.Name, ObstacleParamValueType.String);
            result.stringValue = a;
            return true;
        }

        if (ft == typeof(Vector2))
        {
            Vector2 a = (Vector2)instVal;
            Vector2 b = (Vector2)prefabVal;
            if ((a - b).sqrMagnitude <= 1e-10f) return false;
            result = CreateBaseOverride(childPath, componentType, componentIndex, field.Name, ObstacleParamValueType.Vector2);
            result.vectorValue = new Vector3(a.x, a.y, 0f);
            return true;
        }

        if (ft == typeof(Vector3))
        {
            Vector3 a = (Vector3)instVal;
            Vector3 b = (Vector3)prefabVal;
            if ((a - b).sqrMagnitude <= 1e-10f) return false;
            result = CreateBaseOverride(childPath, componentType, componentIndex, field.Name, ObstacleParamValueType.Vector3);
            result.vectorValue = a;
            return true;
        }

        if (ft == typeof(Color))
        {
            Color a = (Color)instVal;
            Color b = (Color)prefabVal;
            if (Mathf.Approximately(a.r, b.r) &&
                Mathf.Approximately(a.g, b.g) &&
                Mathf.Approximately(a.b, b.b) &&
                Mathf.Approximately(a.a, b.a))
            {
                return false;
            }
            result = CreateBaseOverride(childPath, componentType, componentIndex, field.Name, ObstacleParamValueType.Color);
            result.colorValue = a;
            return true;
        }

        if (ft.IsEnum)
        {
            int a = Convert.ToInt32(instVal);
            int b = Convert.ToInt32(prefabVal);
            if (a == b) return false;
            result = CreateBaseOverride(childPath, componentType, componentIndex, field.Name, ObstacleParamValueType.Enum);
            result.intValue = a;
            return true;
        }

        if (typeof(UnityEngine.Object).IsAssignableFrom(ft))
        {
            UnityEngine.Object a = instVal as UnityEngine.Object;
            UnityEngine.Object b = prefabVal as UnityEngine.Object;
            if (a == b) return false;

#if UNITY_EDITOR
            // Skip scene-instance references (e.g., internal prefab child Transforms) so we never overwrite them with broken references
            if (a != null && !EditorUtility.IsPersistent(a))
            {
                return false;
            }
            if (b != null && !EditorUtility.IsPersistent(b))
            {
                return false;
            }
#endif
            result = CreateBaseOverride(childPath, componentType, componentIndex, field.Name, ObstacleParamValueType.ObjectRef);
            result.objectValue = a;
            return true;
        }

        return false;
    }

    private static ObstacleParamOverride CreateBaseOverride(
        string childPath,
        string componentType,
        int componentIndex,
        string fieldName,
        ObstacleParamValueType valueType)
    {
        return new ObstacleParamOverride
        {
            childPath = childPath,
            componentType = componentType,
            componentIndex = componentIndex,
            fieldName = fieldName,
            valueType = valueType
        };
    }

    private static bool TryReadOverrideValue(ObstacleParamOverride entry, Type fieldType, out object value)
    {
        value = null;
        switch (entry.valueType)
        {
            case ObstacleParamValueType.Int:
                if (fieldType == typeof(int)) { value = entry.intValue; return true; }
                return false;
            case ObstacleParamValueType.Float:
                if (fieldType == typeof(float)) { value = entry.floatValue; return true; }
                return false;
            case ObstacleParamValueType.Bool:
                if (fieldType == typeof(bool)) { value = entry.boolValue; return true; }
                return false;
            case ObstacleParamValueType.String:
                if (fieldType == typeof(string)) { value = entry.stringValue ?? string.Empty; return true; }
                return false;
            case ObstacleParamValueType.Vector2:
                if (fieldType == typeof(Vector2)) { value = new Vector2(entry.vectorValue.x, entry.vectorValue.y); return true; }
                return false;
            case ObstacleParamValueType.Vector3:
                if (fieldType == typeof(Vector3)) { value = entry.vectorValue; return true; }
                return false;
            case ObstacleParamValueType.Color:
                if (fieldType == typeof(Color)) { value = entry.colorValue; return true; }
                return false;
            case ObstacleParamValueType.Enum:
                if (fieldType.IsEnum) { value = Enum.ToObject(fieldType, entry.intValue); return true; }
                return false;
            case ObstacleParamValueType.ObjectRef:
                if (typeof(UnityEngine.Object).IsAssignableFrom(fieldType))
                {
                    if (entry.objectValue == null || fieldType.IsAssignableFrom(entry.objectValue.GetType()))
                    {
                        value = entry.objectValue;
                        return true;
                    }
                }
                return false;
            default:
                return false;
        }
    }
}
