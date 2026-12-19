using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tiny message bus that connects puzzle parts by a string id (no scene references needed).
/// A lever / pressure plate / rune puzzle raises a signal "id = on/off", and bridges, gates and hidden keys listen to it.
/// States are cleared at the start of every level (LevelManager.Awake).
/// </summary>
public static class PuzzleHub
{
    private static readonly Dictionary<string, bool> states = new Dictionary<string, bool>();

    /// <summary>(id, isOn)</summary>
    public static event Action<string, bool> OnSignal;
    /// <summary>Hint text for the UI, e.g. "Wrong order! Try again".</summary>
    public static event Action<string> OnMessage;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void DomainReset()
    {
        states.Clear();
        OnSignal = null;
        OnMessage = null;
    }

    /// <summary>Forget all puzzle states (new level). Listeners stay subscribed.</summary>
    public static void Reset()
    {
        states.Clear();
    }

    public static bool IsOn(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        bool on;
        return states.TryGetValue(id, out on) && on;
    }

    public static void Signal(string id, bool on)
    {
        if (string.IsNullOrEmpty(id)) return;
        if (IsOn(id) == on && states.ContainsKey(id)) return;
        states[id] = on;
        OnSignal?.Invoke(id, on);
    }

    /// <summary>True when every id in a comma separated list is on. Empty list = false.</summary>
    public static bool AllOn(string commaSeparatedIds)
    {
        if (string.IsNullOrEmpty(commaSeparatedIds)) return false;
        string[] ids = commaSeparatedIds.Split(',');
        bool any = false;
        foreach (string raw in ids)
        {
            string id = raw.Trim();
            if (id.Length == 0) continue;
            any = true;
            if (!IsOn(id)) return false;
        }
        return any;
    }

    public static void Message(string text)
    {
        if (!string.IsNullOrEmpty(text)) OnMessage?.Invoke(text);
    }
}
