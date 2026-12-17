using System;
using System.Collections;
using System.Collections.Generic;

namespace Unity.Jobs.LowLevel.Unsafe
{
    public static class JobsUtility
    {
        public static int JobWorkerCount { get; set; }
    }
}

namespace Il2CppInterop.Runtime.InteropTypes
{
    public abstract class Il2CppObjectBase
    {
        public IntPtr Pointer => IntPtr.Zero;
        public T TryCast<T>() where T : Il2CppObjectBase => default!;
    }

    public class Il2CppArrayBase<T> : IEnumerable<T>
    {
        public int Length => 0;
        public T this[int index]
        {
            get => default!;
            set { }
        }
        public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)Array.Empty<T>()).GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}

namespace Il2CppInterop.Runtime.InteropTypes.Arrays
{
    public class Il2CppStructArray<T> : Il2CppInterop.Runtime.InteropTypes.Il2CppArrayBase<T>
    {
        public Il2CppStructArray(int length) { }
    }
}

namespace Il2CppInterop.Runtime.Injection
{
    public static class ClassInjector
    {
        public static void RegisterTypeInIl2Cpp<T>() where T : UnityEngine.MonoBehaviour { }
    }
}

namespace UnityEngine
{
    using Il2CppInterop.Runtime.InteropTypes;

    public class Object : Il2CppObjectBase
    {
        public string name { get; set; }
        public static void Destroy(Object target) { }
        public static void DestroyImmediate(Object target) { }
        public static void DontDestroyOnLoad(Object target) { }
        public static Il2CppArrayBase<T> FindObjectsOfType<T>() where T : Object => new();
    }

    public class Component : Object
    {
        public Transform transform => default!;
        public GameObject gameObject => default!;
        public bool CompareTag(string tag) => false;
        public T GetComponent<T>() => default!;
        public T GetComponentInParent<T>() => default!;
        public Il2CppArrayBase<T> GetComponentsInChildren<T>(bool includeInactive) => new();
    }

    public class Behaviour : Component { public bool enabled { get; set; } }
    public class MonoBehaviour : Behaviour { public MonoBehaviour(IntPtr ptr) { } }

    public class GameObject : Object
    {
        public GameObject(string name) { }
        public Transform transform => default!;
        public int layer { get; set; }
        public bool activeInHierarchy => true;
        public HideFlags hideFlags { get; set; }
        public SceneManagement.Scene scene => default;
        public T AddComponent<T>() where T : Component => default!;
        public T GetComponent<T>() where T : Component => default!;
        public Il2CppArrayBase<T> GetComponentsInChildren<T>(bool includeInactive) => new();
        public void SetActive(bool value) { }
    }

    public class Transform : Component
    {
        public Vector3 position { get; set; }
        public Vector3 localPosition { get; set; }
        public Quaternion rotation { get; set; }
        public Quaternion localRotation { get; set; }
        public Vector3 localScale { get; set; }
        public Vector3 forward => default;
        public Vector3 lossyScale => default;
        public Transform parent => default!;
        public int childCount => 0;
        public Transform GetChild(int index) => default!;
        public void SetParent(Transform parent, bool worldPositionStays) { }
        public void SetPositionAndRotation(Vector3 position, Quaternion rotation) { }
        public Vector3 TransformVector(Vector3 vector) => default;
    }

    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 zero => default;
        public static Vector3 forward => new(0, 0, 1);
        public static Vector3 up => new(0, 1, 0);
        public float magnitude => 0f;
        public float sqrMagnitude => 0f;
        public Vector3 normalized => this;
        public static Vector3 operator +(Vector3 a, Vector3 b) => default;
        public static Vector3 operator -(Vector3 a) => default;
        public static Vector3 operator -(Vector3 a, Vector3 b) => default;
        public static Vector3 operator *(Vector3 a, float b) => default;
        public static float Distance(Vector3 a, Vector3 b) => 0f;
        public static float Angle(Vector3 a, Vector3 b) => 0f;
        public static float SignedAngle(Vector3 a, Vector3 b, Vector3 axis) => 0f;
    }

    public struct Quaternion
    {
        public float x, y, z, w;
        public Quaternion(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Quaternion identity => default;
        public Vector3 eulerAngles => default;
        public static Quaternion Euler(float x, float y, float z) => default;
        public static Quaternion Inverse(Quaternion rotation) => default;
        public static Vector3 operator *(Quaternion q, Vector3 v) => default;
        public static Quaternion operator *(Quaternion a, Quaternion b) => default;
    }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color green => default;
    }

    public struct Bounds { public Vector3 center => default; public Vector3 extents => default; }

    public static class Mathf
    {
        public static float Max(float a, float b) => a;
        public static int Max(int a, int b) => a;
        public static float Min(float a, float b) => a;
        public static float Abs(float a) => a;
        public static float Sqrt(float a) => a;
        public static float Clamp(float value, float min, float max) => value;
        public static int Clamp(int value, int min, int max) => value;
        public static int CeilToInt(float value) => 0;
    }

    public static class Time
    {
        public static float unscaledTime => 0f;
        public static float unscaledDeltaTime => 0.02f;
        public static float fixedDeltaTime => 0.02f;
        public static double realtimeSinceStartupAsDouble => 0.0;
    }

    public static class Physics
    {
        public static Vector3 gravity => new(0, -9.81f, 0);
        public static bool autoSyncTransforms { get; set; }
    }

    public static class Input
    {
        public static bool GetMouseButton(int button) => false;
        public static bool GetKey(KeyCode key) => false;
        public static bool GetKeyDown(KeyCode key) => false;
    }

    public enum KeyCode { None, F7, JoystickButton0 }

    public class Camera : Behaviour { public static Camera main => default!; }

    public class Collider : Component
    {
        public bool enabled { get; set; }
        public bool isTrigger { get; set; }
        public PhysicMaterial sharedMaterial { get; set; }
        public Bounds bounds => default;
        public Vector3 ClosestPoint(Vector3 position) => default;
        public Rigidbody attachedRigidbody => default!;
    }

    public class BoxCollider : Collider { public Vector3 center { get; set; } public Vector3 size { get; set; } }
    public class SphereCollider : Collider { public Vector3 center { get; set; } public float radius { get; set; } }
    public class CapsuleCollider : Collider { public Vector3 center { get; set; } public float radius { get; set; } public float height { get; set; } public int direction { get; set; } }

    public class Mesh : Object { }

    public class MeshCollider : Collider { public Mesh sharedMesh { get; set; } public bool convex { get; set; } }

    public class TerrainData : Object { }

    public class TerrainCollider : Collider { public TerrainData terrainData { get; set; } }

    public class Terrain : Behaviour
    {
        public static GameObject CreateTerrainGameObject(TerrainData assignTerrain) => null;
    }

    public enum WrapMode { Default = 0, Once = 1, Loop = 2, PingPong = 4, ClampForever = 8 }

    public enum AnimatorCullingMode { AlwaysAnimate = 0, CullUpdateTransforms = 1, CullCompletely = 2 }

    public class Avatar : Object { }

    public class AnimationCurve : Il2CppObjectBase
    {
        public int length => 0;
        public float Evaluate(float time) => 0f;
    }

    public class AnimationClip : Object
    {
        public float length => 0f;
        public bool empty => false;
        public bool legacy => false;
        public bool humanMotion => false;
        public WrapMode wrapMode => WrapMode.Loop;
        public void SampleAnimation(GameObject go, float time) { }
    }

    public class RuntimeAnimatorController : Object
    {
        public AnimationClip[] animationClips => Array.Empty<AnimationClip>();
    }

    public struct AnimatorStateInfo
    {
        public int fullPathHash => 0;
        public float normalizedTime => 0f;
        public float length => 0f;
        public float speed => 1f;
        public float speedMultiplier => 1f;
        public bool loop => true;
    }

    public struct AnimatorClipInfo
    {
        public AnimationClip clip => default!;
        public float weight => 1f;
    }

    public class Animator : Behaviour
    {
        public bool isInitialized => true;
        public int layerCount => 1;
        public float speed { get; set; }
        public bool applyRootMotion { get; set; }
        public AnimatorCullingMode cullingMode { get; set; }
        public Avatar avatar { get; set; }
        public RuntimeAnimatorController runtimeAnimatorController { get; set; }
        public AnimatorStateInfo GetCurrentAnimatorStateInfo(int layerIndex) => default;
        public AnimatorClipInfo[] GetCurrentAnimatorClipInfo(int layerIndex) => Array.Empty<AnimatorClipInfo>();
        public void Play(int stateNameHash, int layer, float normalizedTime) { }
        public void Update(float deltaTime) { }
    }

    public class AnimationState : Il2CppObjectBase
    {
        public bool enabled => true;
        public float time => 0f;
        public float speed => 1f;
        public WrapMode wrapMode => WrapMode.Loop;
    }

    public class Animation : Behaviour
    {
        public AnimationClip clip => default!;
        public bool isPlaying => false;
        public AnimationState this[string name] => default!;
    }

    public class PhysicMaterial : Object
    {
        public PhysicMaterial() { }
        public PhysicMaterial(string name) { }
        public float bounciness { get; set; }
        public float dynamicFriction { get; set; }
        public float staticFriction { get; set; }
        public PhysicMaterialCombine bounceCombine { get; set; }
        public PhysicMaterialCombine frictionCombine { get; set; }
    }

    public enum PhysicMaterialCombine { Average, Maximum }

    public enum RigidbodyInterpolation { None, Interpolate, Extrapolate }

    public enum CollisionDetectionMode { Discrete, Continuous, ContinuousDynamic, ContinuousSpeculative }

    [Flags]
    public enum RigidbodyConstraints
    {
        None = 0,
        FreezePositionX = 2,
        FreezePositionY = 4,
        FreezePositionZ = 8,
        FreezeRotationX = 16,
        FreezeRotationY = 32,
        FreezeRotationZ = 64,
        FreezePosition = 14,
        FreezeRotation = 112,
        FreezeAll = 126,
    }

    public class Rigidbody : Component
    {
        public Vector3 position { get; set; }
        public Quaternion rotation { get; set; }
        public Vector3 velocity { get; set; }
        public Vector3 angularVelocity { get; set; }
        public float mass { get; set; }
        public float drag { get; set; }
        public float angularDrag { get; set; }
        public bool useGravity { get; set; }
        public bool isKinematic { get; set; }
        public bool detectCollisions { get; set; }
        public RigidbodyConstraints constraints { get; set; }
        public RigidbodyInterpolation interpolation { get; set; }
        public CollisionDetectionMode collisionDetectionMode { get; set; }
        public float maxAngularVelocity { get; set; }
        public float maxDepenetrationVelocity { get; set; }
        public float sleepThreshold { get; set; }
        public Vector3 centerOfMass { get; set; }
        public Vector3 inertiaTensor { get; set; }
        public Quaternion inertiaTensorRotation { get; set; }
        public void WakeUp() { }
        public void MovePosition(Vector3 position) { }
        public void MoveRotation(Quaternion rotation) { }
    }

    public struct PhysicsScene
    {
        public void Simulate(float step) { }
    }

    public static class PhysicsSceneExtensions
    {
        public static PhysicsScene GetPhysicsScene(SceneManagement.Scene scene) => default;
    }

    public class Shader : Object { public static Shader Find(string name) => default!; }
    public class Material : Object { public Material(Shader shader) { } }

    public class LineRenderer : Component
    {
        public int positionCount { get; set; }
        public Color startColor { get; set; }
        public Color endColor { get; set; }
        public float startWidth { get; set; }
        public float endWidth { get; set; }
        public bool useWorldSpace { get; set; }
        public LineAlignment alignment { get; set; }
        public LineTextureMode textureMode { get; set; }
        public int numCapVertices { get; set; }
        public Rendering.ShadowCastingMode shadowCastingMode { get; set; }
        public bool receiveShadows { get; set; }
        public Material material { get; set; }
        public void SetPositions(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector3> positions) { }
    }

    public enum LineAlignment { View }
    public enum LineTextureMode { Stretch }

    public static class ColorUtility
    {
        public static bool TryParseHtmlString(string htmlString, out Color color) { color = default; return true; }
    }

    public enum HideFlags { DontSave, HideAndDontSave }
}

namespace UnityEngine.Rendering
{
    public enum ShadowCastingMode { Off }
}

namespace Il2CppSystem.Collections.Generic
{
    public class List<T> : Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase
    {
        public int Count => 0;
        public T this[int index] => default!;
    }
}

namespace UnityEngine.SceneManagement
{
    using Il2CppInterop.Runtime.InteropTypes;

    public enum LocalPhysicsMode { None, Physics3D }

    public struct CreateSceneParameters
    {
        public LocalPhysicsMode localPhysicsMode { get; set; }
        public CreateSceneParameters(LocalPhysicsMode mode) { }
    }

    public struct Scene
    {
        public string name => "";
        public int handle => 0;
        public bool isLoaded => true;
        public bool IsValid() => true;
        public Il2CppArrayBase<GameObject> GetRootGameObjects() => new();
        public PhysicsScene GetPhysicsScene() => default;
    }

    public static class SceneManager
    {
        public static Scene GetActiveScene() => default;
        public static Scene CreateScene(string name, CreateSceneParameters parameters) => default;
        public static void SetActiveScene(Scene scene) { }
        public static void MoveGameObjectToScene(GameObject go, Scene scene) { }
        public static object UnloadSceneAsync(Scene scene) => new();
    }
}

namespace BepInEx
{
    [AttributeUsage(AttributeTargets.Class)]
    public class BepInPlugin : Attribute
    {
        public BepInPlugin(string guid, string name, string version) { }
    }

    public static class Paths { public static string ConfigPath => ""; }
}

namespace BepInEx.Configuration
{
    public class ConfigEntry<T>
    {
        public T Value { get; set; } = default!;
        public event EventHandler SettingChanged;
    }

    public class ConfigFile
    {
        public ConfigEntry<T> Bind<T>(string section, string key, T defaultValue, string description) => new();
    }
}

namespace BepInEx.Logging
{
    public class ManualLogSource
    {
        public void LogInfo(object data) { }
        public void LogWarning(object data) { }
        public void LogError(object data) { }
    }
}

namespace BepInEx.Unity.IL2CPP
{
    public abstract class BasePlugin
    {
        public BepInEx.Configuration.ConfigFile Config => default!;
        public BepInEx.Logging.ManualLogSource Log => default!;
        public abstract void Load();
        public T AddComponent<T>() where T : UnityEngine.MonoBehaviour => default!;
    }
}

public class NetworkVar<T> : Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase { public T m_Value = default!; }

public class PhotonView : Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase { public bool isMine => true; }

public class Player : Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase
{
    public float HitForce { get; set; }
    public float LastHitForce { get; set; }
    public float SpinForce { get; set; }
    public int HitCounter { get; set; }
}

public class BallMovement : UnityEngine.MonoBehaviour
{
    public BallMovement(IntPtr ptr) : base(ptr) { }
    public Player Player => default!;
    public PhotonView photonView => default!;
    public UnityEngine.Vector3 Velocity => default;
    public bool SucessfullyCompletedHole => false;
    public NetworkVar<int> m_CurrentHoleNumber => default!;
    public bool IsSpinHeld => false;
    public UnityEngine.Rigidbody m_rigidBody => default!;
    public BallSpinning m_ballSpinning => default!;
    public float initialDrag => 0f;
    public float dragToHitBall => 0f;
    public float angDragToHitBall => 0f;
    public float dragToSlow => 0f;
    public float anglularDragToSlow => 0f;
    public float angDragToSlowBall => 0f;
    public float stoppingDragTimesangDragToSlowBall => 0f;
    public bool SecondTillDrag => false;
    public bool SecondTillDragRunning => false;
    public bool capUntilOverVel => false;
    public bool m_inSand => false;
    public float m_sandDrag => 0f;
    public float m_glueDrag => 0f;
    public float m_environmentalDragToApply => 0f;
    public UnityEngine.AnimationCurve m_PowerCurve => default!;
    public FloatData minForce => default!;
    public FloatData m_maxForce => default!;
}

public class FloatData : UnityEngine.Object
{
    public float Value => 0f;
}

public class BallSpinning : UnityEngine.MonoBehaviour
{
    public BallSpinning(IntPtr ptr) : base(ptr) { }
    public bool HaveSpin => false;
    public float Intensity => 0f;
    public float m_spinCharge => 0f;
}

public class Booster : UnityEngine.MonoBehaviour
{
    public Booster(IntPtr ptr) : base(ptr) { }
    public UnityEngine.Vector3 m_Force { get; set; }
    public int m_DirectionType { get; set; }
}

public class InstantBooster : UnityEngine.MonoBehaviour
{
    public InstantBooster(IntPtr ptr) : base(ptr) { }
    public UnityEngine.Vector3 m_Direction { get; set; }
    public float m_Speed { get; set; }
    public int m_DirectionType { get; set; }
    public bool m_ModifyAngularVelocityDirection { get; set; }
}

public class ConveyorBelt : UnityEngine.MonoBehaviour
{
    public ConveyorBelt(IntPtr ptr) : base(ptr) { }
    public UnityEngine.Vector3 force { get; set; }
    public bool useObjectsRotation { get; set; }
    public bool local { get; set; }
    public bool gradualForce { get; set; }
    public float divideCurVelocityBy { get; set; }
}

public class ConveyorBelt_LevelEditor : UnityEngine.MonoBehaviour
{
    public ConveyorBelt_LevelEditor(IntPtr ptr) : base(ptr) { }
    public UnityEngine.Vector3 m_force { get; set; }
    public bool m_useObjectsRotation { get; set; }
    public bool m_local { get; set; }
    public bool m_gradualForce { get; set; }
    public float m_divideCurVelocityBy { get; set; }
}

public class StaticRotator : UnityEngine.MonoBehaviour
{
    public StaticRotator(IntPtr ptr) : base(ptr) { }
    public bool visualOnly { get; set; }
    public float rotSpeedX { get; set; }
    public float rotSpeedY { get; set; }
    public float rotSpeedZ { get; set; }
    public float maxVel { get; set; }
}

public class PingPongMotion : UnityEngine.MonoBehaviour
{
    public PingPongMotion(IntPtr ptr) : base(ptr) { }
    public UnityEngine.Vector3 startLocation { get; set; }
    public UnityEngine.Vector3 location { get; set; }
    public float startLocationAxis { get; set; }
    public float locationAxis { get; set; }
    public bool x { get; set; }
    public bool y { get; set; }
    public bool z { get; set; }
    public float travelDist { get; set; }
    public float travelSpeed { get; set; }
    public float restTime { get; set; }
    public float timer { get; set; }
    public bool upDown { get; set; }
    public bool useLocalSpace { get; set; }
}

public class VariableSpeedRotation : UnityEngine.MonoBehaviour
{
    public VariableSpeedRotation(IntPtr ptr) : base(ptr) { }
    public float baseRotSpeedX { get; set; }
    public float maxRotSpeedX { get; set; }
    public float baseRotSpeedY { get; set; }
    public float maxRotSpeedY { get; set; }
    public float baseRotSpeedZ { get; set; }
    public float maxRotSpeedZ { get; set; }
    public float slowDownIntervalAngleX { get; set; }
    public float slowDownIntervalAngleY { get; set; }
    public float slowDownIntervalAngleZ { get; set; }
    public bool rigidBody { get; set; }
}

public class BasicRotate : UnityEngine.MonoBehaviour
{
    public BasicRotate(IntPtr ptr) : base(ptr) { }
    public float xRotate { get; set; }
    public float yRotate { get; set; }
    public float zRotate { get; set; }
}

public class ObjectRotation : UnityEngine.MonoBehaviour
{
    public ObjectRotation(IntPtr ptr) : base(ptr) { }
    public UnityEngine.Vector3 rotationAxis { get; set; }
    public float rotationSpeed { get; set; }
}

public class NPCMovement : UnityEngine.MonoBehaviour
{
    public NPCMovement(IntPtr ptr) : base(ptr) { }
}

public class Swing : UnityEngine.MonoBehaviour
{
    public Swing(IntPtr ptr) : base(ptr) { }
}

public class bobbingAnimation : UnityEngine.MonoBehaviour
{
    public bobbingAnimation(IntPtr ptr) : base(ptr) { }
}

public class TeleporterExit : UnityEngine.MonoBehaviour
{
    public TeleporterExit(IntPtr ptr) : base(ptr) { }
    public int m_portalID { get; set; }
    public int GetID() => m_portalID;
}

public class Teleporter : UnityEngine.MonoBehaviour
{
    public Teleporter(IntPtr ptr) : base(ptr) { }
    public Il2CppSystem.Collections.Generic.List<TeleporterExit> m_teleporterExits { get; set; }
    public UnityEngine.Transform m_Destination { get; set; }
    public bool m_ResetVelocityUponTeleportation { get; set; }
    public bool m_isPortal { get; set; }
    public int m_portalID { get; set; }
}

public class TeleportPlayer : UnityEngine.MonoBehaviour
{
    public TeleportPlayer(IntPtr ptr) : base(ptr) { }
    public UnityEngine.Vector3 endPoint { get; set; }
    public bool cullVelocity { get; set; }
}

public class GravityChangeZone : UnityEngine.MonoBehaviour
{
    public GravityChangeZone(IntPtr ptr) : base(ptr) { }
    public float m_DefaultGravityScale { get; set; }
    public UnityEngine.Vector3 m_ArtificialGravityDirection { get; set; }
    public float m_ArtificialGravityScale { get; set; }
    public bool m_DirectionIsLocal { get; set; }
    public bool m_normaliseLocalDirection { get; set; }
    public bool m_UseCustomGravity { get; set; }
    public UnityEngine.Vector3 m_CustomGravity { get; set; }
}

public class TargetVelocityVolume : UnityEngine.MonoBehaviour
{
    public TargetVelocityVolume(IntPtr ptr) : base(ptr) { }
    public UnityEngine.Vector3 m_Direction { get; set; }
    public bool m_UseObjectsRotation { get; set; }
    public float m_Speed { get; set; }
    public UnityEngine.Vector3 m_TargetVelocity { get; set; }
}

public class GravityWell : UnityEngine.MonoBehaviour
{
    public GravityWell(IntPtr ptr) : base(ptr) { }
    public float pullForce { get; set; }
    public float m_maxTimeToReachCore { get; set; }
    public UnityEngine.AnimationCurve gravityWellStreangth { get; set; }
    public UnityEngine.SphereCollider m_outerCollider { get; set; }
    public UnityEngine.SphereCollider m_innerCollider { get; set; }
    public UnityEngine.Vector3 m_pos { get; set; }
    public UnityEngine.Transform m_transform { get; set; }
    public float m_outerRadius { get; set; }
    public float m_innerRadius { get; set; }
}
