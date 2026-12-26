using UnityEngine;
using UnityEngine.InputSystem;

namespace Trainoro
{
    /// <summary>
    /// KI-160: Android's back button arrives as Esc, often pressed and released within one frame, and from any of several
    /// keyboard devices. The Input System only notices such a quick press on a key whose <c>wasPressedThisFrame</c> was read
    /// before, so the first one after the start got lost. Reading it once on every keyboard makes it watch them all.
    /// </summary>
    static class BackKey
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void WatchAll()
        {
            foreach (var d in InputSystem.devices) Watch(d);
            InputSystem.onDeviceChange -= OnDeviceChange; // the editor may keep the old subscription
            InputSystem.onDeviceChange += OnDeviceChange;
        }

        static void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (change == InputDeviceChange.Added) Watch(device);
        }

        static void Watch(InputDevice device)
        {
            if (device is Keyboard k) _ = k.escapeKey.wasPressedThisFrame;
        }
    }
}
