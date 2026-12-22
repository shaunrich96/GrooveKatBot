using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Kaveri.Core;

/// <summary>
/// Persistent skill tree UI. 12 nodes across damage, fire rate, max HP,
* move speed, piercing, spread, shield, and 5 weapon unlocks.
/// Costs raindrops. Progress persists via SaveSystem between runs.
/// </summary>
public class SkillTreeUI : MonoBehaviour
{
    [Header("Node Prefabs")]
    public GameObject nodeButtonPrefab;
    public Transform nodeContainer;

    [Header("Info")]
    public TextMeshProUGUI raindropsText;
    public TextMeshProUGUI descriptionText;

    [Header("Skill Data")]
    [SerializeField] private SkillNodeData[] skills;

    private Button[] nodeButtons;

    private struct SkillNodeData
    {
        public string id;
        public string name;
        public string desc;
        public int cost;
        public int[] prerequisites;
    }

    private void Awake()
    {
        if (skills == null || skills.Length == 0) SetupDefaultSkills();
        nodeButtons = new Button[skills.Length];
    }

    private void SetupDefaultSkills()
    {
        skills = new SkillNodeData[12];
        skills[0] = new SkillNodeData { id = "blade", name = "Blade Mastery", desc = "Melee damage +1", cost = 10, prerequisites = new int[0] };
        skills[1] = new SkillNodeData { id = "rapid", name = "Rapid Draw", desc = "Fire rate +20%", cost = 15, prerequisites = new int[0] };
        skills[2] = new SkillNodeData { id = "iron", name = "Iron Skin", desc = "Max HP +2", cost = 20, prerequisites = new int[0] };
        skills[3] = new SkillNodeData { id = "step", name = "Monsoon Step", desc = "Move speed +20%", cost = 15, prerequisites = new int[0] };
        skills[4] = new SkillNodeData { id = "pierce", name = "Piercing Shot", desc = "Bullets pierce enemies", cost = 25, prerequisites = new int[] { 1 } };
        skills[5] = new SkillNodeData { id = "spread", name = "Spread Shot", desc = "Extra projectile", cost = 25, prerequisites = new int[] { 1 } };
        skills[6] = new SkillNodeData { id = "shield", name = "Shield of Ganesha", desc = "Start runs with 1-hit shield", cost = 30, prerequisites = new int[] { 2 } };
        skills[7] = new SkillNodeData { id = "wbow", name = "Unlock: Thunder Bow", desc = "Sniper playstyle", cost = 40, prerequisites = new int[] { 1 } };
        skills[8] = new SkillNodeData { id = "wgourd", name = "Unlock: Monsoon Gourd", desc = "Crowd control", cost = 40, prerequisites = new int[] { 5 } };
        skills[9] = new SkillNodeData { id = "wbell", name = "Unlock: Temple Bell", desc = "Heavy knockback", cost = 45, prerequisites = new int[] { 2 } };
        skills[10] = new SkillNodeData { id = "wlotus", name = "Unlock: Lotus Shuriken", desc = "Fast dual throws", cost = 45, prerequisites = new int[] { 4 } };
        skills[11] = new SkillNodeData { id = "arch", name = "Archmage", desc = "All damage +30%", cost = 60, prerequisites = new int[] { 0, 1, 2 } };
    }

    public void Refresh()
    {
        if (nodeContainer == null || nodeButtonPrefab == null) return;

        // Clear existing
        foreach (Transform child in nodeContainer)
            Destroy(child.gameObject);

        if (raindropsText != null)
            raindropsText.text = $"Raindrops: {GameManager.Instance.raindrops}";

        for (int i = 0; i < skills.Length; i++)
        {
            var data = skills[i];
            bool owned = SaveSystem.Instance.GetSkillFlag(i);
            bool canBuy = !owned && GameManager.Instance.CanAfford(data.cost) &&
                          PrerequisitesMet(data.prerequisites);

            var go = Instantiate(nodeButtonPrefab, nodeContainer);
            var btn = go.GetComponentInChildren<Button>();
            var txt = go.GetComponentInChildren<TextMeshProUGUI>();

            string status = owned ? "OWNED" : canBuy ? $"COST {data.cost}" : "LOCKED";
            txt.text = $"{data.name}\n{status}";

            btn.interactable = canBuy;
            var img = go.GetComponent<Image>();
            if (owned) img.color = new Color(0.2f, 0.4f, 0.6f, 1f);
            else if (canBuy) img.color = new Color(0.1f, 0.2f, 0.3f, 1f);
            else img.color = new Color(0.05f, 0.05f, 0.08f, 1f);

            int index = i;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() => BuySkill(index));

            nodeButtons[i] = btn;
        }
    }

    private bool PrerequisitesMet(int[] reqs)
    {
        if (reqs == null) return true;
        foreach (int r in reqs)
            if (!SaveSystem.Instance.GetSkillFlag(r)) return false;
        return true;
    }

    private void BuySkill(int index)
    {
        var data = skills[index];
        if (!GameManager.Instance.CanAfford(data.cost)) return;
        if (!PrerequisitesMet(data.prerequisites)) return;

        GameManager.Instance.SpendRaindrops(data.cost);
        SaveSystem.Instance.SetSkillFlag(index, true);
        ApplySkillEffect(data.id);

        // Unlock weapon if applicable
        if (data.id.StartsWith("w"))
        {
            int weaponIndex = index - 7; // wbow=7, wgourd=8, wbell=9, wlotus=10
            if (weaponIndex >= 0 && weaponIndex < 5)
                SaveSystem.Instance.SetWeaponFlag(weaponIndex, true);
        }

        Refresh();
    }

    private void ApplySkillEffect(string id)
    {
        var player = FindObjectOfType<PlayerController>();
        if (player == null) return;

        switch (id)
        {
            case "blade": player.stats.damage += 0.5f; break;
            case "rapid": player.stats.fireRate *= 0.8f; break;
            case "iron": player.stats.maxHp += 2; player.stats.currentHp += 2; break;
            case "step": player.stats.moveSpeed *= 1.2f; break;
            case "pierce": break; // handled in bullet logic
            case "spread": player.stats.spreadShotActive = true; break;
            case "shield": player.stats.shieldActive = true; break;
            case "arch": player.stats.damage *= 1.3f; break;
        }
    }
}
