using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace TahoeCompanion
{
    // every hook goes through here, one by one: after a game patch a renamed or missing method only loses
    // that hook, and the log says which (summary line "hooks: x ok, y failed")
    internal static class Hooks
    {
        private static readonly List<string> Ok = new(), Failed = new();

        public static void Patch(Harmony h, MethodBase? target, HarmonyMethod? prefix = null, HarmonyMethod? postfix = null,
            [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            var where = $"{Path.GetFileNameWithoutExtension(file)}:{line}";
            if (target == null)
            {
                Failed.Add($"{where} (method not found)");
                Plugin.Logger.LogError($"hook {where}: method not found");
                return;
            }
            var name = $"{target.DeclaringType?.Name}.{target.Name}";
            foreach (var skip in Plugin.Settings.SkipHooks)
                if (name.IndexOf(skip, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Plugin.Logger.LogWarning($"hook {name} skipped (Debug.SkipHooks)");
                    return;
                }
            var owner = LogNative(name, target);
            if (owner != null)
            {
                // two methods, one body: a second detour on top of the first breaks the copied jump and the game
                // dies minutes later (SIText.SetText and set_text in 27.1). the first hook already covers both
                Ok.Add($"{name} (shares {owner})");
                Plugin.Logger.LogWarning($"hook {name} skipped: same code as {owner}, already hooked");
                return;
            }
            try
            {
                h.Patch(target, prefix: prefix, postfix: postfix);
                Ok.Add(name);
            }
            catch (Exception ex)
            {
                Failed.Add($"{name} ({where})");
                Plugin.Logger.LogError($"hook {name} ({where}) failed: {ex.GetType().Name}: {ex.Message}");
            }
        }

        // native address and first bytes of the target, written before the detour goes in. two targets on one
        // address (the linker folded identical bodies) or a body that ends in a few bytes would let the detour
        // overwrite code that isn't ours
        private static readonly Dictionary<long, (string Name, MethodBase Method)> Seen = new();

        // returns the name of another hooked method with the same code, or null
        private static string? LogNative(string name, MethodBase target)
        {
            try
            {
                var field = Il2CppInterop.Common.Il2CppInteropUtils.GetIl2CppMethodInfoPointerFieldForGeneratedMethod(target);
                if (field == null)
                {
                    Plugin.Logger.LogInfo($"native {name}: no method info field");
                    return null;
                }
                if (field.GetValue(null) is not IntPtr info || info == IntPtr.Zero)
                {
                    Plugin.Logger.LogInfo($"native {name}: {field.Name} is empty");
                    return null;
                }
                var code = System.Runtime.InteropServices.Marshal.ReadIntPtr(info);
                var bytes = new byte[24];
                System.Runtime.InteropServices.Marshal.Copy(code, bytes, 0, bytes.Length);
                Plugin.Logger.LogInfo($"native {name} @{code.ToInt64():X}: {BitConverter.ToString(bytes).Replace('-', ' ')}");
                // the same method hooked twice is fine, harmony merges the patches into one detour
                if (Seen.TryGetValue(code.ToInt64(), out var other))
                    return other.Method == target ? null : other.Name;
                Seen[code.ToInt64()] = (name, target);
                return null;
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogInfo($"native {name}: {ex.GetType().Name}");
                return null;
            }
        }

        // a whole feature (its type lookups can throw after a game update before any hook is made)
        public static void Feature(string name, Action install)
        {
            try { install(); }
            catch (Exception ex)
            {
                Failed.Add($"feature {name}");
                Plugin.Logger.LogError($"feature {name} failed: {ex.GetType().Name}: {ex.Message}");
            }
        }

        public static void Summary()
        {
            Plugin.Logger.LogInfo($"hooks: {Ok.Count} ok, {Failed.Count} failed" + (Failed.Count > 0 ? ": " + string.Join("; ", Failed) : ""));
        }
    }
}
