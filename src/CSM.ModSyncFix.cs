using System;
using System.Collections.Generic;
using System.Reflection;
using CitiesHarmony.API;
using CSM.API;
using CSM.API.Commands;
using CSM.API.Helpers;
using CSM.BaseGame.Commands.Data.Areas;
using CSM.BaseGame.Commands.Data.Net;
using CSM.BaseGame.Commands.Handler.Areas;
using CSM.BaseGame.Commands.Handler.Net;
using HarmonyLib;
using ICities;
using ProtoBuf;

namespace CSM.ModSyncFix
{
    public class ModSyncFixMod : IUserMod
    {
        public string Name
        {
            get { return "CSM.ModSyncFix"; }
        }

        public string Description
        {
            get { return "Real-time CSM sync fixes for 81 Tiles and Network Anarchy (no /sync needed)"; }
        }

        public void OnEnabled()
        {
            HarmonyHelper.DoOnHarmonyReady(Patcher.PatchAll);
        }

        public void OnDisabled()
        {
            if (HarmonyHelper.IsHarmonyInstalled)
            {
                Patcher.UnpatchAll();
            }
        }
    }

    public class ModSyncFixConnection : Connection
    {
        public ModSyncFixConnection()
        {
            Name = "CSM.ModSyncFix";
            Enabled = true;
            ModClass = typeof(ModSyncFixMod);
            CommandAssemblies.Add(typeof(ModSyncFixConnection).Assembly);
        }

        public override void RegisterHandlers()
        {
            Patcher.PatchAll();
        }

        public override void UnregisterHandlers()
        {
            Patcher.UnpatchAll();
        }
    }

    [ProtoContract]
    public class NetworkAnarchyStateCommand : CommandBase
    {
        [ProtoMember(1)]
        public bool Anarchy { get; set; }

        [ProtoMember(2)]
        public bool Bending { get; set; }

        [ProtoMember(3)]
        public bool NodeSnapping { get; set; }

        [ProtoMember(4)]
        public bool Collision { get; set; }

        [ProtoMember(5)]
        public bool StraightSlope { get; set; }

        [ProtoMember(6)]
        public int Mode { get; set; }

        [ProtoMember(7)]
        public int Elevation { get; set; }

        [ProtoMember(8)]
        public int MaxSegmentLength { get; set; }

        public bool SameAs(NetworkAnarchyStateCommand other)
        {
            if (other == null)
            {
                return false;
            }
            return Anarchy == other.Anarchy
                && Bending == other.Bending
                && NodeSnapping == other.NodeSnapping
                && Collision == other.Collision
                && StraightSlope == other.StraightSlope
                && Mode == other.Mode
                && Elevation == other.Elevation
                && MaxSegmentLength == other.MaxSegmentLength;
        }
    }

    public class NetworkAnarchyStateHandler : CommandHandler<NetworkAnarchyStateCommand>
    {
        private static readonly object SyncLock = new object();
        private static readonly Dictionary<int, NetworkAnarchyStateCommand> PeerStates = new Dictionary<int, NetworkAnarchyStateCommand>();

        protected override void Handle(NetworkAnarchyStateCommand command)
        {
            if (command == null)
            {
                return;
            }
            lock (SyncLock)
            {
                PeerStates[command.SenderId] = command;
            }
        }

        public static NetworkAnarchyStateCommand GetState(int senderId)
        {
            lock (SyncLock)
            {
                NetworkAnarchyStateCommand state;
                if (PeerStates.TryGetValue(senderId, out state))
                {
                    return state;
                }
                return null;
            }
        }

        public static void Clear()
        {
            lock (SyncLock)
            {
                PeerStates.Clear();
            }
        }
    }

    internal static class NetworkAnarchyReflect
    {
        private static bool _initialized;
        private static bool _available;
        private static Type _naType;
        private static Type _modesType;
        private static FieldInfo _instanceField;
        private static FieldInfo _elevationField;
        private static PropertyInfo _anarchyProp;
        private static PropertyInfo _bendingProp;
        private static PropertyInfo _nodeSnappingProp;
        private static PropertyInfo _collisionProp;
        private static PropertyInfo _straightSlopeProp;
        private static PropertyInfo _modeProp;
        private static PropertyInfo _maxSegmentLengthProp;

        public static bool IsAvailable
        {
            get
            {
                EnsureInit();
                return _available;
            }
        }

        private static void EnsureInit()
        {
            if (_initialized)
            {
                return;
            }
            _initialized = true;
            try
            {
                Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < assemblies.Length; i++)
                {
                    Type t = assemblies[i].GetType("NetworkAnarchy.NetworkAnarchy", false);
                    if (t != null)
                    {
                        _naType = t;
                        _modesType = assemblies[i].GetType("NetworkAnarchy.Modes", false);
                        break;
                    }
                }
                if (_naType == null)
                {
                    return;
                }

                BindingFlags staticFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
                BindingFlags instFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

                _instanceField = _naType.GetField("instance", staticFlags);
                _elevationField = _naType.GetField("m_elevation", instFlags);
                _anarchyProp = _naType.GetProperty("Anarchy", staticFlags);
                _bendingProp = _naType.GetProperty("Bending", staticFlags);
                _nodeSnappingProp = _naType.GetProperty("NodeSnapping", staticFlags);
                _collisionProp = _naType.GetProperty("Collision", staticFlags);
                _straightSlopeProp = _naType.GetProperty("StraightSlope", instFlags);
                _modeProp = _naType.GetProperty("mode", instFlags);
                _maxSegmentLengthProp = _naType.GetProperty("MaxSegmentLength", instFlags);

                _available = (_anarchyProp != null && _collisionProp != null);
                if (_available)
                {
                    Log.Info("[CSM.ModSyncFix] Hooked NetworkAnarchy state synchronization.");
                }
            }
            catch (Exception ex)
            {
                _available = false;
                Log.Warn("[CSM.ModSyncFix] NetworkAnarchy reflection init skipped: " + ex.Message);
            }
        }

        public static void Reset()
        {
            _initialized = false;
            _available = false;
        }

        public static NetworkAnarchyStateCommand Capture()
        {
            EnsureInit();
            if (!_available)
            {
                return null;
            }
            try
            {
                NetworkAnarchyStateCommand state = new NetworkAnarchyStateCommand();
                state.Anarchy = (bool)_anarchyProp.GetValue(null, null);
                state.Bending = _bendingProp != null ? (bool)_bendingProp.GetValue(null, null) : true;
                state.NodeSnapping = _nodeSnappingProp != null ? (bool)_nodeSnappingProp.GetValue(null, null) : true;
                state.Collision = (bool)_collisionProp.GetValue(null, null);

                object inst = _instanceField != null ? _instanceField.GetValue(null) : null;
                if (inst != null)
                {
                    if (_straightSlopeProp != null && _straightSlopeProp.CanRead)
                    {
                        state.StraightSlope = (bool)_straightSlopeProp.GetValue(inst, null);
                    }
                    if (_modeProp != null && _modeProp.CanRead)
                    {
                        object modeVal = _modeProp.GetValue(inst, null);
                        if (modeVal != null)
                        {
                            state.Mode = Convert.ToInt32(modeVal);
                        }
                    }
                    if (_elevationField != null)
                    {
                        object elevVal = _elevationField.GetValue(inst);
                        if (elevVal != null)
                        {
                            state.Elevation = Convert.ToInt32(elevVal);
                        }
                    }
                    if (_maxSegmentLengthProp != null && _maxSegmentLengthProp.CanRead)
                    {
                        state.MaxSegmentLength = Convert.ToInt32(_maxSegmentLengthProp.GetValue(inst, null));
                    }
                }
                return state;
            }
            catch (Exception ex)
            {
                Log.Warn("[CSM.ModSyncFix] Capture failed: " + ex.Message);
                return null;
            }
        }

        public static void Apply(NetworkAnarchyStateCommand state, bool applyInstanceFields)
        {
            EnsureInit();
            if (!_available || state == null)
            {
                return;
            }
            try
            {
                if (_anarchyProp != null && _anarchyProp.CanWrite)
                {
                    _anarchyProp.SetValue(null, state.Anarchy, null);
                }
                if (_bendingProp != null && _bendingProp.CanWrite)
                {
                    _bendingProp.SetValue(null, state.Bending, null);
                }
                if (_nodeSnappingProp != null && _nodeSnappingProp.CanWrite)
                {
                    _nodeSnappingProp.SetValue(null, state.NodeSnapping, null);
                }
                if (_collisionProp != null && _collisionProp.CanWrite)
                {
                    _collisionProp.SetValue(null, state.Collision, null);
                }

                if (applyInstanceFields)
                {
                    object inst = _instanceField != null ? _instanceField.GetValue(null) : null;
                    if (inst != null)
                    {
                        if (_straightSlopeProp != null && _straightSlopeProp.CanWrite)
                        {
                            _straightSlopeProp.SetValue(inst, state.StraightSlope, null);
                        }
                        if (_modeProp != null && _modeProp.CanWrite && _modesType != null)
                        {
                            object enumVal = Enum.ToObject(_modesType, state.Mode);
                            _modeProp.SetValue(inst, enumVal, null);
                        }
                        if (_elevationField != null)
                        {
                            _elevationField.SetValue(inst, state.Elevation);
                        }
                        if (_maxSegmentLengthProp != null && _maxSegmentLengthProp.CanWrite && state.MaxSegmentLength > 0)
                        {
                            _maxSegmentLengthProp.SetValue(inst, state.MaxSegmentLength, null);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warn("[CSM.ModSyncFix] Apply failed: " + ex.Message);
            }
        }
    }

    internal static class Patcher
    {
        private const string HarmonyId = "com.csm.modsyncfix";
        private static bool _patched;
        private static Harmony _harmony;

        public static void PatchAll()
        {
            if (_patched)
            {
                return;
            }
            try
            {
                _harmony = new Harmony(HarmonyId);

                // Patch 1: UnlockAreaHandler.Handle (fixes 81 Tiles 9x9 grid vs hardcoded 5x5)
                MethodInfo unlockHandle = typeof(UnlockAreaHandler).GetMethod(
                    "Handle",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                    null,
                    new Type[] { typeof(UnlockAreaCommand) },
                    null);
                if (unlockHandle != null)
                {
                    MethodInfo unlockPrefix = typeof(UnlockAreaHandlerPatch).GetMethod("Prefix", BindingFlags.Public | BindingFlags.Static);
                    _harmony.Patch(unlockHandle, new HarmonyMethod(unlockPrefix), null, null, null);
                    Log.Info("[CSM.ModSyncFix] Patched UnlockAreaHandler.Handle for 81 Tiles.");
                }
                else
                {
                    Log.Warn("[CSM.ModSyncFix] Could not find UnlockAreaHandler.Handle.");
                }

                // Patch 2: NetTool.CreateNode (19-param overload) — broadcast local NetworkAnarchy state
                Type[] createNodeParams = new Type[]
                {
                    typeof(NetInfo),
                    typeof(NetTool.ControlPoint),
                    typeof(NetTool.ControlPoint),
                    typeof(NetTool.ControlPoint),
                    typeof(FastList<NetTool.NodePosition>),
                    typeof(int),
                    typeof(bool),
                    typeof(bool),
                    typeof(bool),
                    typeof(bool),
                    typeof(bool),
                    typeof(bool),
                    typeof(bool),
                    typeof(ushort),
                    typeof(ushort).MakeByRefType(),
                    typeof(ushort).MakeByRefType(),
                    typeof(ushort).MakeByRefType(),
                    typeof(int).MakeByRefType(),
                    typeof(int).MakeByRefType()
                };
                MethodInfo createNode = typeof(NetTool).GetMethod(
                    "CreateNode",
                    BindingFlags.Public | BindingFlags.Static,
                    null,
                    createNodeParams,
                    null);
                if (createNode != null)
                {
                    MethodInfo createNodePrefix = typeof(NetToolCreateNodePatch).GetMethod("Prefix", BindingFlags.Public | BindingFlags.Static);
                    _harmony.Patch(createNode, new HarmonyMethod(createNodePrefix), null, null, null);
                    Log.Info("[CSM.ModSyncFix] Patched NetTool.CreateNode (19-param) for NetworkAnarchy broadcast.");
                }
                else
                {
                    Log.Warn("[CSM.ModSyncFix] Could not find 19-param NetTool.CreateNode overload.");
                }

                // Patch 3: NodeCreateHandler.Handle — apply sender's NetworkAnarchy state and restore local state
                MethodInfo nodeHandle = typeof(NodeCreateHandler).GetMethod(
                    "Handle",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                    null,
                    new Type[] { typeof(NodeCreateCommand) },
                    null);
                if (nodeHandle != null)
                {
                    MethodInfo nodePrefix = typeof(NodeCreateHandlerPatch).GetMethod("Prefix", BindingFlags.Public | BindingFlags.Static);
                    MethodInfo nodeFinalizer = typeof(NodeCreateHandlerPatch).GetMethod("Finalizer", BindingFlags.Public | BindingFlags.Static);
                    _harmony.Patch(nodeHandle, new HarmonyMethod(nodePrefix), null, null, new HarmonyMethod(nodeFinalizer));
                    Log.Info("[CSM.ModSyncFix] Patched NodeCreateHandler.Handle for NetworkAnarchy replay.");
                }
                else
                {
                    Log.Warn("[CSM.ModSyncFix] Could not find NodeCreateHandler.Handle.");
                }

                // Patch 4: ColossalFramework.UI.UIComponent circular m_Parent guards
                Type uiType = typeof(ColossalFramework.UI.UIComponent);
                BindingFlags uiFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

                MethodInfo ensureLayout = uiType.GetMethod("EnsureLayoutExists", uiFlags, null, Type.EmptyTypes, null);
                if (ensureLayout != null)
                {
                    MethodInfo ensurePrefix = typeof(EnsureLayoutExistsPatch).GetMethod("Prefix", BindingFlags.Public | BindingFlags.Static);
                    MethodInfo ensureFinalizer = typeof(EnsureLayoutExistsPatch).GetMethod("Finalizer", BindingFlags.Public | BindingFlags.Static);
                    _harmony.Patch(ensureLayout, new HarmonyMethod(ensurePrefix), null, null, new HarmonyMethod(ensureFinalizer));
                    Log.Info("[CSM.ModSyncFix] Patched UIComponent.EnsureLayoutExists cycle guard.");
                }
                else
                {
                    Log.Warn("[CSM.ModSyncFix] Could not find UIComponent.EnsureLayoutExists.");
                }

                string[] boolGetters = new string[] { "get_isEnabled", "get_isVisible", "get_isInteractive" };
                MethodInfo getterPrefix = typeof(UIBoolGetterGuard).GetMethod("Prefix", BindingFlags.Public | BindingFlags.Static);
                MethodInfo getterFinalizer = typeof(UIBoolGetterGuard).GetMethod("Finalizer", BindingFlags.Public | BindingFlags.Static);
                int patchedGetters = 0;
                for (int i = 0; i < boolGetters.Length; i++)
                {
                    MethodInfo getter = uiType.GetMethod(boolGetters[i], uiFlags, null, Type.EmptyTypes, null);
                    if (getter != null)
                    {
                        _harmony.Patch(getter, new HarmonyMethod(getterPrefix), null, null, new HarmonyMethod(getterFinalizer));
                        patchedGetters++;
                    }
                    else
                    {
                        Log.Warn("[CSM.ModSyncFix] Could not find UIComponent." + boolGetters[i]);
                    }
                }
                Log.Info("[CSM.ModSyncFix] Patched " + patchedGetters + " UIComponent bool getter cycle guards.");

                MethodInfo attachMethod = uiType.GetMethod("AttachUIComponent", uiFlags, null, new Type[] { typeof(UnityEngine.GameObject) }, null);
                if (attachMethod != null)
                {
                    MethodInfo attachPrefix = typeof(AttachUIComponentGuard).GetMethod("Prefix", BindingFlags.Public | BindingFlags.Static);
                    _harmony.Patch(attachMethod, new HarmonyMethod(attachPrefix), null, null, null);
                    Log.Info("[CSM.ModSyncFix] Patched UIComponent.AttachUIComponent cycle prevention.");
                }
                else
                {
                    Log.Warn("[CSM.ModSyncFix] Could not find UIComponent.AttachUIComponent.");
                }

                _patched = true;
            }
            catch (Exception ex)
            {
                Log.Error("[CSM.ModSyncFix] Failed to apply patches: " + ex.Message, ex);
            }
        }

        public static void UnpatchAll()
        {
            if (!_patched || _harmony == null)
            {
                return;
            }
            try
            {
                _harmony.UnpatchAll(HarmonyId);
                _patched = false;
                NetworkAnarchyStateHandler.Clear();
                NetworkAnarchyReflect.Reset();
                NetToolCreateNodePatch.Reset();
                Log.Info("[CSM.ModSyncFix] Unpatched all hooks.");
            }
            catch (Exception ex)
            {
                Log.Error("[CSM.ModSyncFix] Failed to unpatch: " + ex.Message, ex);
            }
        }
    }

    public static class UnlockAreaHandlerPatch
    {
        public static bool Prefix(UnlockAreaCommand command)
        {
            if (command == null || GameAreaManager.instance == null)
            {
                return false;
            }

            IgnoreHelper.Instance.StartIgnore();
            try
            {
                int resolution = 5;
                int[] grid = GameAreaManager.instance.m_areaGrid;
                if (grid != null && grid.Length == 81)
                {
                    resolution = 9;
                }
                else if (GameAreaManager.instance.m_maxAreaCount == 81)
                {
                    resolution = 9;
                }

                int area = (command.Z * resolution) + command.X;
                if (grid != null && area >= 0 && area < grid.Length)
                {
                    GameAreaManager.instance.UnlockArea(area);
                }
                else
                {
                    Log.Warn("[CSM.ModSyncFix] Ignored out-of-bounds area unlock: x=" + command.X + " z=" + command.Z + " res=" + resolution);
                }
            }
            finally
            {
                IgnoreHelper.Instance.EndIgnore();
            }

            return false;
        }
    }

    public static class NetToolCreateNodePatch
    {
        private static NetworkAnarchyStateCommand _lastSentState;

        public static void Reset()
        {
            _lastSentState = null;
        }

        public static void Prefix(bool test)
        {
            // Ignore ghost/preview calls
            if (test)
            {
                return;
            }
            if (IgnoreHelper.Instance.IsIgnored())
            {
                return;
            }
            if (Command.CurrentRole == MultiplayerRole.None)
            {
                return;
            }
            if (!NetworkAnarchyReflect.IsAvailable)
            {
                return;
            }

            NetworkAnarchyStateCommand current = NetworkAnarchyReflect.Capture();
            if (current == null)
            {
                return;
            }
            if (current.SameAs(_lastSentState))
            {
                return;
            }

            _lastSentState = current;
            if (Command.SendToAll != null)
            {
                Command.SendToAll(current);
            }
        }
    }

    public static class NodeCreateHandlerPatch
    {
        public static void Prefix(NodeCreateCommand command, out NetworkAnarchyStateCommand __state)
        {
            __state = null;
            if (!NetworkAnarchyReflect.IsAvailable)
            {
                return;
            }

            NetworkAnarchyStateCommand local = NetworkAnarchyReflect.Capture();
            if (local == null)
            {
                return;
            }
            __state = local;

            NetworkAnarchyStateCommand remote = command != null ? NetworkAnarchyStateHandler.GetState(command.SenderId) : null;
            if (remote != null)
            {
                NetworkAnarchyReflect.Apply(remote, true);
            }
            else
            {
                // Safe fallback when sender hasn't broadcast state yet: never block valid remote placements
                NetworkAnarchyStateCommand safe = new NetworkAnarchyStateCommand();
                safe.Anarchy = true;
                safe.Bending = local.Bending;
                safe.NodeSnapping = local.NodeSnapping;
                safe.Collision = false;
                NetworkAnarchyReflect.Apply(safe, false);
            }
        }

        public static Exception Finalizer(Exception __exception, NetworkAnarchyStateCommand __state)
        {
            if (__state != null)
            {
                NetworkAnarchyReflect.Apply(__state, true);
            }
            return __exception;
        }
    }

    internal static class UIComponentCycleGuard
    {
        public static readonly FieldInfo ParentField = typeof(ColossalFramework.UI.UIComponent).GetField(
            "m_Parent",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

        private static int _logCount;

        public static void BreakCycle(ColossalFramework.UI.UIComponent comp, string where)
        {
            if (comp == null || ParentField == null)
            {
                return;
            }
            try
            {
                ParentField.SetValue(comp, null);
                if (_logCount < 10)
                {
                    _logCount++;
                    string compName = string.Empty;
                    try { compName = comp.name; } catch { }
                    Log.Warn("[CSM.ModSyncFix] Broke circular UIComponent.m_Parent in " + where + " on '" + compName + "' (" + comp.GetType().FullName + ")");
                }
            }
            catch (Exception ex)
            {
                if (_logCount < 10)
                {
                    _logCount++;
                    Log.Warn("[CSM.ModSyncFix] Failed breaking m_Parent cycle in " + where + ": " + ex.Message);
                }
            }
        }
    }

    public static class EnsureLayoutExistsPatch
    {
        [ThreadStatic]
        private static int _depth;

        public static bool Prefix(ColossalFramework.UI.UIComponent __instance, out bool __state)
        {
            if (_depth >= 32)
            {
                UIComponentCycleGuard.BreakCycle(__instance, "EnsureLayoutExists");
                __state = false;
                return false;
            }
            _depth++;
            __state = true;
            return true;
        }

        public static Exception Finalizer(Exception __exception, bool __state)
        {
            if (__state && _depth > 0)
            {
                _depth--;
            }
            return __exception;
        }
    }

    public static class UIBoolGetterGuard
    {
        [ThreadStatic]
        private static int _depth;

        public static bool Prefix(ColossalFramework.UI.UIComponent __instance, ref bool __result, out bool __state)
        {
            if (_depth >= 32)
            {
                UIComponentCycleGuard.BreakCycle(__instance, "UIBoolGetter");
                __result = false;
                __state = false;
                return false;
            }
            _depth++;
            __state = true;
            return true;
        }

        public static Exception Finalizer(Exception __exception, bool __state)
        {
            if (__state && _depth > 0)
            {
                _depth--;
            }
            return __exception;
        }
    }

    public static class AttachUIComponentGuard
    {
        public static bool Prefix(ColossalFramework.UI.UIComponent __instance, UnityEngine.GameObject go, ref ColossalFramework.UI.UIComponent __result)
        {
            if (go == null || __instance == null || UIComponentCycleGuard.ParentField == null)
            {
                return true;
            }

            ColossalFramework.UI.UIComponent child = go.GetComponent<ColossalFramework.UI.UIComponent>();
            if (child == null)
            {
                return true;
            }

            ColossalFramework.UI.UIComponent cur = __instance;
            int steps = 0;
            while (cur != null && steps < 64)
            {
                if (ReferenceEquals(cur, child))
                {
                    string childName = string.Empty;
                    try { childName = child.name; } catch { }
                    Log.Warn("[CSM.ModSyncFix] Prevented circular AttachUIComponent on '" + childName + "' (" + child.GetType().FullName + ")");
                    __result = child;
                    return false;
                }
                cur = UIComponentCycleGuard.ParentField.GetValue(cur) as ColossalFramework.UI.UIComponent;
                steps++;
            }
            return true;
        }
    }
}
