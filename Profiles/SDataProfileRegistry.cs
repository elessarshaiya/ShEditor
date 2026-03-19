using System.IO;

namespace ShEditor.Profiles;

public static class SDataProfileRegistry
{
    private static readonly Dictionary<string, SDataProfile> s_profiles = new(StringComparer.OrdinalIgnoreCase)
    {
        ["DBItemData"] = new SDataProfile(
            "DBItemData",
            "Items",
            "Parsec.Shaiya.Item.DBItemData",
            "Parsec.Shaiya.Item.DBItemText",
            "ItemType",
            "ItemTypeId",
            new[] { "ItemType", "Type" },
            new[] { "ItemTypeId", "TypeId" },
            new[] { "Name", "ItemName", "Text", "Title", "DisplayName" },
            new[] { "Description", "Desc", "Info", "Tooltip", "Remark", "Comment", "EffectText", "Text" },
            new[] { "ItemType", "ItemTypeId", "Country", "Special", "ItemSkill", "Icon", "ReqLevel" },
            new[] { "ReqLevel", "Country", "Special", "ItemSkill", "Icon" },
            SupportsIcons: true),

        ["DBSkillData"] = new SDataProfile(
            "DBSkillData",
            "Skills",
            null,
            null,
            "SkillId",
            "SkillLevel",
            new[] { "SkillID", "SkillId", "ID", "Id" },
            new[] { "SkillLevel", "Level", "Lv" },
            new[] { "Name", "SkillName", "Text", "Title" },
            new[] { "Description", "Desc", "Info", "Tooltip", "Explain", "EffectText", "Text" },
            new[] { "SkillID", "SkillLevel", "Type", "AttackType", "Country", "NeedSP", "NeedMp" },
            new[] { "Range", "KeepTime", "DelayTime", "Country", "NeedWeaponType" }),

        ["DBMonsterData"] = new SDataProfile(
            "DBMonsterData",
            "Monsters",
            null,
            null,
            "MobId",
            "Level",
            new[] { "MobID", "MobId", "ID", "Id" },
            new[] { "Level", "MobLevel", "Lv" },
            new[] { "Name", "MobName", "Text", "Title" },
            new[] { "Description", "Desc", "Info", "Tooltip", "Text" },
            new[] { "MobID", "Level", "Health", "Exp", "AiType", "Family" },
            new[] { "Size", "Country", "AttackType", "QuestType" }),

        ["DBNpcData"] = new SDataProfile(
            "DBNpcData",
            "NPCs",
            null,
            null,
            "NpcId",
            "Type",
            new[] { "NpcID", "NpcId", "ID", "Id" },
            new[] { "Type", "NpcType" },
            new[] { "Name", "NpcName", "Text", "Title" },
            new[] { "Description", "Desc", "Info", "Text" },
            new[] { "NpcID", "Type", "Country", "Model", "Map" },
            new[] { "Country", "QuestType", "Type", "ShopType" }),

        ["DBNpcSkillData"] = new SDataProfile(
            "DBNpcSkillData",
            "NPC Skills",
            null,
            null,
            "NpcId",
            "SkillId",
            new[] { "NpcID", "NpcId", "ID", "Id" },
            new[] { "SkillID", "SkillId", "Skill", "SkillNo" },
            new[] { "Name", "SkillName", "Text", "Title" },
            new[] { "Description", "Desc", "Info", "Text" },
            new[] { "NpcID", "SkillID", "Level", "UseHP", "UseMP" },
            new[] { "DelayTime", "Range", "Type" }),

        ["npcquest"] = new SDataProfile(
            "npcquest",
            "NPC Quest / Shops",
            null,
            null,
            "Id",
            "SubId",
            new[] { "NpcID", "NpcId", "MerchantId", "MerchantID", "QuestID", "QuestId", "GatekeeperId", "GateKeeperId", "MobID", "MobId", "ID", "Id" },
            new[] { "ItemTypeId", "ItemID", "ItemId", "TypeId", "Order", "Index", "Page", "Slot" },
            new[] { "Name", "NpcName", "MerchantName", "QuestName", "ItemName", "MobName", "Text", "Title" },
            new[] { "Description", "Desc", "Text", "Message", "Dialog", "Info" },
            new[] { "NpcID", "MerchantId", "QuestID", "MobID", "ItemType", "ItemTypeId", "Count", "Map" },
            new[] { "Page", "Slot", "Type", "ShopType", "Country", "Order", "MinLevel", "MaxLevel" }),

        ["DBSetItemData"] = new SDataProfile(
            "DBSetItemData",
            "Set Items",
            null,
            null,
            "SetId",
            "Group",
            new[] { "SetID", "SetId", "ID", "Id" },
            new[] { "Group", "SetGroup", "Type" },
            new[] { "Name", "SetName", "Text", "Title" },
            new[] { "Description", "Desc", "Info", "Text" },
            new[] { "SetID", "Group", "Country", "Type" },
            new[] { "NeedCount", "BonusType", "BonusValue" }),
    };

    public static SDataProfile Resolve(string dataPath)
    {
        var fileStem = Path.GetFileNameWithoutExtension(dataPath);
        if (!string.IsNullOrWhiteSpace(fileStem) && s_profiles.TryGetValue(fileStem, out var profile))
            return profile;

        return new SDataProfile(
            fileStem,
            fileStem,
            null,
            null,
            "KeyA",
            "KeyB",
            new[] { "ID", "Id", "Type", "Index", "No" },
            new[] { "TypeId", "SubId", "Level", "Group" },
            SDataFieldProfile.NameCandidates,
            SDataFieldProfile.DescriptionCandidates,
            new[] { "ID", "Type", "TypeId", "Level", "Country", "Index" },
            new[] { "Family", "Map", "Range", "Model", "Group", "Country" });
    }
}
