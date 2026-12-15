using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace _Project.Scripts.Fleet.Targets
{
    [Serializable]
    public class TargetStatusRecord
    {
        public string targetId;
        public float repairRemainingA;
        public float repairRemainingB;
        public float repairRemainingC;
        public long savedAtUtc;
        public List<string> destroyedIds = new List<string>();
    }

    [Serializable]
    public class TargetStatusSaveData
    {
        public int version = 1;
        public List<TargetStatusRecord> targets = new List<TargetStatusRecord>();
    }

    public static class TargetStatusFile
    {
        private const string FileName = "target_status.json";
        private const int CurrentVersion = 1;

        public static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

        public static void Write(string targetId, float repairA, float repairB, float repairC, List<string> destroyedIds = null)
        {
            if (string.IsNullOrEmpty(targetId))
                return;

            TargetStatusSaveData data = ReadOrNew();
            TargetStatusRecord record = Find(data, targetId);
            if (record == null)
            {
                record = new TargetStatusRecord { targetId = targetId };
                data.targets.Add(record);
            }

            record.repairRemainingA = Mathf.Max(0f, repairA);
            record.repairRemainingB = Mathf.Max(0f, repairB);
            record.repairRemainingC = Mathf.Max(0f, repairC);
            record.savedAtUtc = DateTime.UtcNow.Ticks;
            record.destroyedIds = destroyedIds != null ? new List<string>(destroyedIds) : new List<string>();

            data.version = CurrentVersion;
            File.WriteAllText(FilePath, JsonUtility.ToJson(data, true));
            Debug.Log($"[TargetStatus] Wrote {targetId} A={repairA:0.0} B={repairB:0.0} C={repairC:0.0}");
            Debug.Log($"[TargetStatus] destroyed={record.destroyedIds.Count}");
        }

        public static bool TryGet(string targetId, out float repairA, out float repairB, out float repairC)
        {
            return TryGet(targetId, out repairA, out repairB, out repairC, out _);
        }

        public static bool TryGet(string targetId, out float repairA, out float repairB, out float repairC, out List<string> destroyedIds)
        {
            repairA = 0f;
            repairB = 0f;
            repairC = 0f;
            destroyedIds = new List<string>();
            if (string.IsNullOrEmpty(targetId) || !File.Exists(FilePath))
                return false;

            TargetStatusSaveData data = JsonUtility.FromJson<TargetStatusSaveData>(File.ReadAllText(FilePath));
            TargetStatusRecord record = Find(data, targetId);
            if (record == null)
                return false;

            float elapsed = record.savedAtUtc > 0
                ? (float)(DateTime.UtcNow - new DateTime(record.savedAtUtc, DateTimeKind.Utc)).TotalSeconds
                : 0f;

            repairA = Mathf.Max(0f, record.repairRemainingA - elapsed);
            repairB = Mathf.Max(0f, record.repairRemainingB - elapsed);
            repairC = Mathf.Max(0f, record.repairRemainingC - elapsed);
            if (record.destroyedIds != null)
                destroyedIds.AddRange(record.destroyedIds);
            return true;
        }

        private static TargetStatusSaveData ReadOrNew()
        {
            if (!File.Exists(FilePath))
                return new TargetStatusSaveData();

            TargetStatusSaveData data = JsonUtility.FromJson<TargetStatusSaveData>(File.ReadAllText(FilePath));
            if (data == null)
                data = new TargetStatusSaveData();
            if (data.targets == null)
                data.targets = new List<TargetStatusRecord>();
            return data;
        }

        private static TargetStatusRecord Find(TargetStatusSaveData data, string targetId)
        {
            if (data?.targets == null)
                return null;

            for (int i = 0; i < data.targets.Count; i++)
            {
                if (data.targets[i] != null && data.targets[i].targetId == targetId)
                    return data.targets[i];
            }

            return null;
        }
    }
}