using System;
using System.Collections.Generic;
using UnityEngine;

public class GhostJournal : MonoBehaviour
{
    [Serializable]
    private class SaveData
    {
        public int totalScore;
        public List<GhostData> discoveredGhosts = new List<GhostData>();
    }

    private const string SaveKey = "ghost-scanner.progress.v1";
    private SaveData saveData = new SaveData();

    public int TotalScore => saveData.totalScore;
    public IReadOnlyList<GhostData> DiscoveredGhosts => saveData.discoveredGhosts;
    public event Action Changed;

    private void Awake()
    {
        Load();
    }

    public bool Register(GhostData ghost)
    {
        if (ghost == null || string.IsNullOrWhiteSpace(ghost.Id))
        {
            throw new ArgumentException("A discovered ghost must have a valid ID.", nameof(ghost));
        }

        saveData.totalScore = (int)Math.Min(int.MaxValue, (long)saveData.totalScore + ghost.ScoreValue);
        bool firstDiscovery = true;

        foreach (GhostData entry in saveData.discoveredGhosts)
        {
            if (entry.Id == ghost.Id)
            {
                firstDiscovery = false;
                break;
            }
        }

        if (firstDiscovery)
        {
            saveData.discoveredGhosts.Add(ghost.Copy());
        }

        Save();
        Changed?.Invoke();
        return firstDiscovery;
    }

    public bool IsDiscovered(string ghostId)
    {
        foreach (GhostData entry in saveData.discoveredGhosts)
        {
            if (entry.Id == ghostId)
            {
                return true;
            }
        }

        return false;
    }

    public void ResetProgress()
    {
        saveData = new SaveData();
        PlayerPrefs.DeleteKey(SaveKey);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    private void Load()
    {
        LoadJson(PlayerPrefs.GetString(SaveKey, string.Empty));
    }

    private void LoadJson(string json)
    {
        saveData = new SaveData();
        if (string.IsNullOrWhiteSpace(json))
        {
            return;
        }

        try
        {
            SaveData loadedData = JsonUtility.FromJson<SaveData>(json);
            if (loadedData == null)
            {
                return;
            }

            loadedData.totalScore = Mathf.Max(0, loadedData.totalScore);
            var validDiscoveries = new List<GhostData>();
            var seenIds = new HashSet<string>();
            if (loadedData.discoveredGhosts != null)
            {
                foreach (GhostData entry in loadedData.discoveredGhosts)
                {
                    if (entry == null || string.IsNullOrWhiteSpace(entry.Id) || !seenIds.Add(entry.Id))
                    {
                        continue;
                    }

                    validDiscoveries.Add(entry.Copy());
                }
            }

            loadedData.discoveredGhosts = validDiscoveries;
            saveData = loadedData;
        }
        catch (ArgumentException)
        {
            Debug.LogWarning("Ghost Scanner: saved progress is invalid; starting with an empty journal.");
        }
    }

    private void Save()
    {
        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(saveData));
        PlayerPrefs.Save();
    }
}
