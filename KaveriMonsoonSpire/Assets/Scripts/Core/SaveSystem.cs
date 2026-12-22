using UnityEngine;

namespace Kaveri.Core
{
    [System.Serializable]
    public class SaveData
    {
        public int raindrops = 0;
        public int maxLevelUnlocked = 1;
        public bool[] skillFlags = new bool[12]; // one per skill node
        public bool[] weaponFlags = new bool[5]; // veena, bow, gourd, bell, lotus
        public int maxHp = 4;
        public float damageMult = 1f;
        public float fireRateMult = 1f;
        public float moveSpeedMult = 1f;
    }

    /// <summary>
    /// Persistent save system using PlayerPrefs. Skill tree progress, unlocked
    /// weapons, raindrops, and max level persist between runs.
    /// </summary>
    public class SaveSystem : MonoBehaviour
    {
        public static SaveSystem Instance { get; private set; }
        public SaveData saveData = new SaveData();

        private const string SaveKey = "Kaveri_Save_v1";

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        public void Save()
        {
            string json = JsonUtility.ToJson(saveData);
            PlayerPrefs.SetString(SaveKey, json);
            PlayerPrefs.Save();
        }

        public void Load()
        {
            if (PlayerPrefs.HasKey(SaveKey))
            {
                string json = PlayerPrefs.GetString(SaveKey);
                saveData = JsonUtility.FromJson<SaveData>(json);
            }
            else
            {
                saveData = new SaveData();
                saveData.weaponFlags[0] = true; // Veena blade unlocked by default
                Save();
            }
        }

        public void ResetSave()
        {
            PlayerPrefs.DeleteKey(SaveKey);
            saveData = new SaveData();
            saveData.weaponFlags[0] = true;
            Save();
        }

        public bool GetSkillFlag(int index)
        {
            if (index < 0 || index >= saveData.skillFlags.Length) return false;
            return saveData.skillFlags[index];
        }

        public void SetSkillFlag(int index, bool value)
        {
            if (index < 0 || index >= saveData.skillFlags.Length) return;
            saveData.skillFlags[index] = value;
            Save();
        }

        public bool GetWeaponFlag(int index)
        {
            if (index < 0 || index >= saveData.weaponFlags.Length) return false;
            return saveData.weaponFlags[index];
        }

        public void SetWeaponFlag(int index, bool value)
        {
            if (index < 0 || index >= saveData.weaponFlags.Length) return;
            saveData.weaponFlags[index] = value;
            Save();
        }
    }
}
