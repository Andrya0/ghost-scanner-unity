using System;
using UnityEngine;

[Serializable]
public class GhostData
{
    [SerializeField] private string id = "whisper";
    [SerializeField] private string displayName = "The Whisper";
    [SerializeField, Range(1, 5)] private int dangerLevel = 1;
    [SerializeField, Min(1)] private int scoreValue = 100;

    public string Id => id;
    public string DisplayName => displayName;
    public int DangerLevel => dangerLevel;
    public int ScoreValue => scoreValue;

    public GhostData()
    {
    }

    public GhostData(string id, string displayName, int dangerLevel, int scoreValue)
    {
        this.id = id;
        this.displayName = displayName;
        this.dangerLevel = Mathf.Clamp(dangerLevel, 1, 5);
        this.scoreValue = Mathf.Max(1, scoreValue);
    }

    public GhostData Copy()
    {
        return new GhostData(id, displayName, dangerLevel, scoreValue);
    }
}
