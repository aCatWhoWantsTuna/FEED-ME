using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Defines the visual and target color type of a monster.
/// </summary>
public enum MonsterType
{
    Pink = 0,
    Blue = 1
}

/// <summary>
/// Defines which side of the monster the speech bubble is placed on.
/// </summary>
public enum SpeechBubbleDirection
{
    RightOfMonster = 0,
    LeftOfMonster = 1,
    Custom = 2
}

/// <summary>
/// Serializable data representing a single monster group instance in a level.
/// </summary>
[Serializable]
public class MonsterSpawnData
{
    [Tooltip("Monster type (Pink targets RedCandy, Blue targets BlueCandy).")]
    public MonsterType monsterType = MonsterType.Pink;

    [Tooltip("Tag of the candy this monster wants to eat (e.g., RedCandy or BlueCandy).")]
    public string targetColorTag = "RedCandy";

    [Tooltip("Number of candies required to satisfy this monster.")]
    public int targetAmount = 3;

    [Tooltip("World position of the root MonsterGroup transform.")]
    public Vector3 groupPosition;

    [Tooltip("World position of the Monster body itself (used for exact placement regardless of pivot offset).")]
    public Vector3 monsterWorldPosition;

    [Tooltip("Which side of the monster the speech bubble appears on.")]
    public SpeechBubbleDirection speechBubbleDirection = SpeechBubbleDirection.RightOfMonster;

    [Tooltip("World-space offset of the SpeechBubble relative to the Monster body.")]
    public Vector3 speechBubbleOffsetFromMonster = new Vector3(2.08f, 0.74f, 0f);

    [Tooltip("Anchored position of the NumberText inside the SpeechBubble.")]
    public Vector2 numberTextAnchoredPosition = new Vector2(-1.2f, -1.67f);

    [Tooltip("Local position of the CandyIcon inside the SpeechBubble.")]
    public Vector3 candyIconLocalPosition = new Vector3(0.7f, -0.8f, 0f);
}

/// <summary>
/// Supported value types for per-instance custom script parameter overrides on obstacle prefabs.
/// </summary>
public enum ObstacleParamValueType
{
    Int = 0,
    Float = 1,
    Bool = 2,
    String = 3,
    Vector2 = 4,
    Vector3 = 5,
    Color = 6,
    Enum = 7,
    ObjectRef = 8
}

/// <summary>
/// Stores a single Inspector field override on a custom MonoBehaviour script attached to an obstacle prefab instance.
/// </summary>
[Serializable]
public class ObstacleParamOverride
{
    [Tooltip("Relative hierarchy path from the obstacle root (empty string for root).")]
    public string childPath = "";

    [Tooltip("Full type name of the MonoBehaviour component.")]
    public string componentType;

    [Tooltip("Zero-based index among components of the same type on the target GameObject.")]
    public int componentIndex = 0;

    [Tooltip("Serialized field name on the component.")]
    public string fieldName;

    public ObstacleParamValueType valueType;
    public int intValue;
    public float floatValue;
    public bool boolValue;
    public string stringValue;
    public Vector3 vectorValue;
    public Color colorValue = Color.white;
    public UnityEngine.Object objectValue;
}

/// <summary>
/// Stores custom JSON payload exported by components implementing ILevelObstacleConfigurable.
/// </summary>
[Serializable]
public class ObstacleCustomComponentData
{
    public string childPath = "";
    public string componentType;
    public int componentIndex = 0;
    public string jsonData;
}

/// <summary>
/// Serializable data representing an extra obstacle, platform, or tutorial visual prop in a level.
/// </summary>
[Serializable]
public class ObstacleSpawnData
{
    [Tooltip("Name of the spawned object in the hierarchy.")]
    public string objectName = "Obstacle";

    [Tooltip("Optional prefab to instantiate for this obstacle.")]
    public GameObject obstaclePrefab;

    [Tooltip("Optional identifier if resolved via LevelDatabase.")]
    public string obstacleId;

    [Tooltip("Sprite to display when spawned without a prefab (e.g., platform or tutorial hint sprite).")]
    public Sprite sprite;

    [Tooltip("Sorting order for the SpriteRenderer when spawned without a prefab.")]
    public int sortingOrder = 0;

    [Tooltip("Whether to attach a BoxCollider2D when spawned without a prefab.")]
    public bool hasBoxCollider = false;

    [Tooltip("BoxCollider2D offset when hasBoxCollider is true.")]
    public Vector2 colliderOffset = Vector2.zero;

    [Tooltip("BoxCollider2D size when hasBoxCollider is true.")]
    public Vector2 colliderSize = Vector2.one;

    public Vector3 position;
    public Vector3 eulerAngles;
    public Vector3 scale = Vector3.one;

    [Tooltip("Per-level serialized field overrides for custom scripts on the obstacle prefab.")]
    public List<ObstacleParamOverride> paramOverrides = new List<ObstacleParamOverride>();

    [Tooltip("Optional custom JSON data for obstacle scripts implementing ILevelObstacleConfigurable.")]
    public List<ObstacleCustomComponentData> customComponentData = new List<ObstacleCustomComponentData>();
}

/// <summary>
/// ScriptableObject storing all configuration data needed to initialize a level.
/// </summary>
[CreateAssetMenu(fileName = "Level_New", menuName = "FeedMe/Level Data", order = 1)]
public class LevelData : ScriptableObject
{
    [Header("-- Basic Level Info --")]
    [Tooltip("Display or identifier name for this level (e.g., Lv1).")]
    public string levelName = "Level_1";

    [Tooltip("Optional preview thumbnail displayed in the upper half of the Level Select info card.")]
    public Sprite levelThumbnail;

    [Tooltip("Prerequisite level that must be cleared before this level is unlocked. Leave empty (None) if unlocked by default.")]
    public LevelData prerequisiteLevel;

    [Tooltip("Maximum number of pen strokes allowed in this level.")]
    public int maxPens = 2;

    [Header("-- Pipe & Candy Spawn Settings --")]
    [Tooltip("World position of the candy SpawnPoint.")]
    public Vector3 spawnPointPosition = new Vector3(0f, 4.68f, 0f);

    [Tooltip("World position of the Pipe visual object.")]
    public Vector3 pipePosition = new Vector3(0f, 6.94f, 0f);

    [Tooltip("Time interval (in seconds) between each spawned candy.")]
    public float spawnInterval = 0.8f;

    [Tooltip("Random horizontal offset range applied when spawning candies.")]
    public float spawnRandomOffset = 0.05f;

    [Header("-- Candy Queue (Waves) --")]
    [Tooltip("Ordered sequence of candy waves spawned from the pipe.")]
    public List<CandyWave> candyWaves = new List<CandyWave>();

    [Header("-- Monsters in Level --")]
    [Tooltip("List of all monster groups and their positions/targets in this level.")]
    public List<MonsterSpawnData> monsters = new List<MonsterSpawnData>();

    [Header("-- Extra Obstacles / Platforms --")]
    [Tooltip("Optional extra obstacles or platforms placed in this level.")]
    public List<ObstacleSpawnData> obstacles = new List<ObstacleSpawnData>();
}
