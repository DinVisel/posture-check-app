using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;

namespace PostureCheck
{
    /// <summary>
    /// Works around a start-up race between two packages on phones. App UI (pulled in by Inference Engine) turns on
    /// EnhancedTouch at SubsystemRegistration; the Input System resets EnhancedTouch's state at the same stage. When
    /// the reset runs second, EnhancedTouch is "off" but its device listener is still hooked up, and the touchscreen
    /// added at scene load throws "ArgumentException: 'InputUpdateType.None' is not a valid update mask".
    /// This runs after both and before the touchscreen is added: it turns EnhancedTouch on again (a clean state) and
    /// removes the stale second copy of its listeners.
    /// </summary>
    static class EnhancedTouchRepair
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        static void Repair()
        {
            // App UI only enables it on phones; if it is on, the order was fine and nothing needs repairing.
            if (!Application.isMobilePlatform || Application.isEditor || EnhancedTouchSupport.enabled) return;
            try
            {
                const BindingFlags Flags = BindingFlags.Static | BindingFlags.NonPublic;
                var onDevice = typeof(EnhancedTouchSupport).GetMethod("OnDeviceChange", Flags);
                var onSettings = typeof(EnhancedTouchSupport).GetMethod("OnSettingsChange", Flags);
                var beginUpdate = typeof(UnityEngine.InputSystem.EnhancedTouch.Touch).GetMethod("BeginUpdate", Flags);
                if (onDevice == null || onSettings == null || beginUpdate == null)
                {
                    Debug.LogWarning("EnhancedTouchRepair: Input System internals changed; repair skipped.");
                    return;
                }

                EnhancedTouchSupport.Enable(); // sets up the state again and adds its listeners a second time
                // Remove one copy of each listener, so each runs once (the stale copy from App UI's call is the other one).
                InputSystem.onDeviceChange -= (Action<InputDevice, InputDeviceChange>)Delegate.CreateDelegate(
                    typeof(Action<InputDevice, InputDeviceChange>), onDevice);
                InputSystem.onSettingsChange -= (Action)Delegate.CreateDelegate(typeof(Action), onSettings);
                InputSystem.onBeforeUpdate -= (Action)Delegate.CreateDelegate(typeof(Action), beginUpdate);
                Debug.Log("EnhancedTouchRepair: EnhancedTouch state restored after the start-up reset.");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"EnhancedTouchRepair: repair failed ({e.GetType().Name}: {e.Message}).");
            }
        }
    }
}
