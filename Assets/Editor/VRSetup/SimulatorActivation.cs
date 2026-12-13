using System;
using System.IO;
using System.Reflection;
using Microsoft.Win32;
using UnityEditor;

namespace VRAssessment.EditorSetup
{
    /// <summary>
    /// Selects the Meta XR Simulator as the Play Mode OpenXR runtime.
    ///
    /// Why this is per SESSION, not run-once: in SDK v210 the selection is a set of environment
    /// variables on the editor process (XR_SELECTED_RUNTIME_JSON, XR_RUNTIME_JSON,
    /// META_XRSIM_CONFIG_JSON). They vanish when Unity closes, so they are re-applied once each time
    /// the editor starts (SessionState survives script reloads, not restarts).
    ///
    /// Primary path: Meta's own (internal) XRSimUtils.ActivateSimulator via reflection, so Meta's
    /// bookkeeping (previous-runtime backup, telemetry id) stays consistent.
    /// Fallback: set the same variables directly, mirroring XRSimUtils.
    /// </summary>
    internal static class SimulatorActivation
    {
        private const string SessionKey = "VRAssessment.Setup.SimulatorActivated";
        private const string XRSimProtocolKey = @"SOFTWARE\Classes\xrsim\shell\open\command";

        public static void ResetSessionFlag() => SessionState.EraseBool(SessionKey);

        public static void ApplyOncePerSession()
        {
            if (SessionState.GetBool(SessionKey, false))
            {
                VRProjectSetup.Log("Meta XR Simulator runtime: already applied this editor session (skipped).");
                return;
            }

            if (TryActivateViaMeta(out string detail) || TryActivateDirectly(out detail))
            {
                SessionState.SetBool(SessionKey, true);
                VRProjectSetup.Log("Play Mode OpenXR runtime = Meta XR Simulator (" + detail + ").");
            }
            else
            {
                VRProjectSetup.Manual("Could not select the Meta XR Simulator as Play Mode runtime (" + detail + "). " +
                                      "Use the Meta XR Simulator toggle in the editor toolbar, or Project Settings > " +
                                      "XR Plug-in Management > OpenXR > Play Mode OpenXR Runtime.");
                SessionState.SetBool(SessionKey, true); // do not spam every reload; retried next editor session
            }
        }

        private static bool TryActivateViaMeta(out string detail)
        {
            try
            {
                Type utilsType = Type.GetType("Meta.XR.Simulator.Editor.XRSimUtils, MetaXRSimulatorCore.Editor");
                Type originType = Type.GetType("Meta.XR.Simulator.Editor.Origin, MetaXRSimulatorCore.Editor");
                if (utilsType == null || originType == null)
                {
                    detail = "Meta XRSimUtils type not found";
                    return false;
                }

                object utils = Activator.CreateInstance(utilsType, true);
                MethodInfo isActivated = utilsType.GetMethod("IsSimulatorActivated", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                MethodInfo activate = utilsType.GetMethod("ActivateSimulator", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (isActivated == null || activate == null)
                {
                    detail = "XRSimUtils methods not found";
                    return false;
                }

                if ((bool)isActivated.Invoke(utils, null))
                {
                    detail = "already active";
                    return true;
                }

                object origin = Enum.Parse(originType, "Settings");
                activate.Invoke(utils, new[] { (object)true /* forceHideDialog */, origin });

                bool active = (bool)isActivated.Invoke(utils, null);
                detail = active ? "via Meta XRSimUtils.ActivateSimulator" : "Meta ActivateSimulator returned without activating";
                return active;
            }
            catch (Exception e)
            {
                detail = "Meta activation threw: " + (e.InnerException ?? e).Message;
                return false;
            }
        }

        private static bool TryActivateDirectly(out string detail)
        {
            string installDir = FindInstallDirectory();
            if (installDir == null)
            {
                detail = "simulator install not found in registry (xrsim protocol)";
                return false;
            }

            string runtimeJson = Path.GetFullPath(Path.Combine(installDir, "meta_openxr_simulator.json"));
            if (!File.Exists(runtimeJson))
            {
                detail = "missing " + runtimeJson;
                return false;
            }
            string configJson = Path.GetFullPath(Path.Combine(installDir, "config", "sim_core_configuration.json"));

            Backup("XR_RUNTIME_JSON", "XR_RUNTIME_JSON_PREV", runtimeJson);
            Backup("XR_SELECTED_RUNTIME_JSON", "XR_SELECTED_RUNTIME_JSON_PREV", runtimeJson);
            Backup("META_XRSIM_CONFIG_JSON", "META_XRSIM_CONFIG_JSON_PREV", configJson);
            Environment.SetEnvironmentVariable("XR_RUNTIME_JSON", runtimeJson);
            Environment.SetEnvironmentVariable("XR_SELECTED_RUNTIME_JSON", runtimeJson);
            Environment.SetEnvironmentVariable("META_XRSIM_CONFIG_JSON", configJson);

            detail = "environment variables set directly -> " + runtimeJson;
            return true;
        }

        private static void Backup(string key, string backupKey, string newValue)
        {
            string current = Environment.GetEnvironmentVariable(key);
            if (!string.IsNullOrEmpty(current) && current != newValue)
            {
                Environment.SetEnvironmentVariable(backupKey, current);
            }
        }

        private static string FindInstallDirectory()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(XRSimProtocolKey) ??
                                         Registry.LocalMachine.OpenSubKey(XRSimProtocolKey))
                {
                    if (!(key?.GetValue(string.Empty) is string command) || string.IsNullOrWhiteSpace(command)) return null;
                    // Formats seen: "C:\...\MetaXRSimulator.exe" "%1"   or   C:\...\MetaXRSimulator.exe %1
                    string exe = command.Trim();
                    exe = exe.StartsWith("\"") ? exe.Substring(1, exe.IndexOf('"', 1) - 1)
                                               : exe.Substring(0, exe.IndexOf(".exe", StringComparison.OrdinalIgnoreCase) + 4);
                    return Path.GetDirectoryName(exe);
                }
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
