using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Il2Cpp;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;

[assembly: MelonInfo(typeof(EarthDemoFourthPet.Core), "EarthDemo Fourth Pet", "0.8.1", "dsh")]
[assembly: MelonGame("earthwarrior0906", "earthwarrior0906")]

namespace EarthDemoFourthPet;

public sealed class Core : MelonMod
{
    private readonly List<ExtraPetSlot> _extraSlots = new();
    private readonly HudSlotView[] _nativeViews = new HudSlotView[4];

    public static Core Instance { get; private set; }

    private IntPtr _playerPtr;
    private float _nextStatusLog;
    private int _hudPage;
    private int _selectedExtraSlotIndex;
    private RectTransform _hudGridParentRt;
    private bool _warehousePositionsCaptured;
    private Vector2 _warehousePos1;
    private Vector2 _warehousePos2;
    private Vector2 _warehousePos3;
    private bool _settlementActive;
    private bool _settlementPositionsCaptured;
    private Vector2 _settlePos1;
    private Vector2 _settlePos2;
    private Vector2 _settlePos3;
    private RectTransform _settleParentRt;
    private bool _settleHasLayoutGroup;
    private Text _settleHint;
    private GameObject _settleHintParent;
    private ExtraPetSlot _activeExtraSlotUpdate;
    private IntPtr _activeExtraSlotPtr;
    private float _petUiReadyAt = -1f;

    public override void OnInitializeMelon()
    {
        Instance = this;
        ConfigStore.Load(Directory.GetCurrentDirectory());
        BuildExtraSlots();
        LoggerInstance.Msg($"Extra Pet loaded. Slots={_extraSlots.Count + 3}, Extra={_extraSlots.Count}, PageSize={GetPageSize()}, Config={ConfigStore.FilePath}");
    }

    private void BuildExtraSlots()
    {
        _extraSlots.Clear();
        for (int i = 0; i < ConfigStore.Current.MaxExtraSlots; i++)
        {
            string petId = i < ConfigStore.Current.ExtraPetIds.Count
                ? ConfigStore.Current.ExtraPetIds[i] ?? ""
                : "";
            _extraSlots.Add(new ExtraPetSlot
            {
                SlotNumber = 4 + i,
                PetId = petId
            });
        }
        if (_selectedExtraSlotIndex >= _extraSlots.Count)
        {
            _selectedExtraSlotIndex = 0;
        }
    }

    private static int GetPageSize()
    {
        return Mathf.Clamp(ConfigStore.Current.PageSize, 1, 6);
    }

    private int GetPageCount()
    {
        int total = 3 + _extraSlots.Count;
        return Mathf.Max(1, Mathf.CeilToInt(total / (float)GetPageSize()));
    }

    public override void OnUpdate()
    {
        try
        {
            if (Input.GetKeyDown(KeyCode.F8))
            {
                CycleSelectedExtraSlot(1);
            }
            if (Input.GetKeyDown(KeyCode.F6))
            {
                CycleSelectedExtraTarget();
            }
            if (Input.GetKeyDown(KeyCode.F9))
            {
                ToggleEnabled();
            }
            if (Input.GetKeyDown(KeyCode.F7))
            {
                DumpUi();
            }
            if (Input.GetKeyDown(KeyCode.T))
            {
                _hudPage = (_hudPage + 1) % GetPageCount();
                LoggerInstance.Msg($"HUD page -> {_hudPage + 1}/{GetPageCount()}");
            }

            var gm = GameManager._instance;
            if (!ConfigStore.Current.Enabled)
            {
                _hudPage = 0;
                if (gm != null)
                {
                    RecoverMissingPetsWhenDisabled(gm);
                    DespawnAllExtraSlots(gm, returnPet: true);
                    ApplyHudPage(gm);
                    UpdateSettlementVisibility(gm);
                }
                return;
            }

            if (gm == null || gm.player == null)
            {
                if (gm != null)
                {
                    ApplyHudPage(gm);
                    UpdateSettlementVisibility(gm);
                }
                return;
            }

            IntPtr playerPtr = gm.player.m_CachedPtr;
            if (playerPtr != _playerPtr)
            {
                if (_playerPtr != IntPtr.Zero)
                {
                    DespawnAllExtraSlots(gm, returnPet: true);
                }
                _playerPtr = playerPtr;
                foreach (var slot in _extraSlots)
                {
                    slot.NextTryAt = 0f;
                }
            }

            var nativeIds = GetNativeActiveIds(gm);
            var usedIds = new HashSet<string>(nativeIds);
            foreach (var slot in _extraSlots)
            {
                if (slot.Npc == null)
                {
                    continue;
                }
                if (string.IsNullOrEmpty(slot.PetId) || nativeIds.Contains(slot.PetId) || usedIds.Contains(slot.PetId))
                {
                    LoggerInstance.Warning($"Extra slot #{slot.SlotNumber} pet {slot.PetId} conflicts with another active slot; releasing it.");
                    DespawnExtraSlot(slot, gm, returnPet: false);
                    slot.NextTryAt = Time.unscaledTime + 0.5f;
                    continue;
                }
                usedIds.Add(slot.PetId);
            }

            foreach (var slot in _extraSlots)
            {
                if (slot.Npc != null && !slot.IsDead && slot.Npc.man != null && slot.Npc.man.state == Man.State.dead)
                {
                    MarkSlotDead(slot);
                }
                if (slot.IsDead)
                {
                    if (slot.RestCd > 0f)
                    {
                        slot.RestCd -= Time.deltaTime;
                    }
                    else
                    {
                        TryReviveSlot(slot, gm);
                    }
                }
            }

            foreach (var slot in _extraSlots)
            {
                bool uiReady = IsPetUiReady();
                if (uiReady)
                {
                    if (_petUiReadyAt < 0f) _petUiReadyAt = Time.unscaledTime;
                }
                else
                {
                    _petUiReadyAt = -1f;
                }
                bool spawnReady = uiReady && _petUiReadyAt >= 0f
                    && Time.unscaledTime >= _petUiReadyAt + 4f;
                if (slot.Npc == null && !slot.IsDead && spawnReady && Time.unscaledTime >= slot.NextTryAt)
                {
                    slot.NextTryAt = Time.unscaledTime + 1.5f;
                    TrySpawnSlot(gm, slot);
                }
            }

            foreach (var slot in _extraSlots)
            {
                if (slot.Npc != null && slot.View == null && MainUi._instance != null
                    && MainUi._instance.battlePetUi_3 != null)
                {
                    CreateExtraHud(slot);
                }
                if (slot.Npc != null && slot.View != null)
                {
                    UpdateExtraHud(slot);
                }
            }

            ApplyHudPage(gm);
            UpdateSettlementVisibility(gm);

            if (Time.unscaledTime >= _nextStatusLog)
            {
                _nextStatusLog = Time.unscaledTime + 5f;
                LogStatus(gm);
            }
        }
        catch (Exception ex)
        {
            LoggerInstance.Error($"OnUpdate: {ex}");
        }
    }

    private void ToggleEnabled()
    {
        ConfigStore.Current.Enabled = !ConfigStore.Current.Enabled;
        ConfigStore.Save();
        LoggerInstance.Msg($"Extra pets enabled={ConfigStore.Current.Enabled}");
        if (!ConfigStore.Current.Enabled)
        {
            DespawnAllExtraSlots(GameManager._instance, returnPet: true);
        }
        else
        {
            foreach (var slot in _extraSlots)
            {
                slot.NextTryAt = 0f;
            }
        }
    }

    private void CycleSelectedExtraTarget()
    {
        if (_extraSlots.Count > 1)
        {
            _selectedExtraSlotIndex = (_selectedExtraSlotIndex + 1) % _extraSlots.Count;
            LoggerInstance.Msg($"F8 target -> extra slot #{_extraSlots[_selectedExtraSlotIndex].SlotNumber}");
        }
    }

    private void TrySpawnSlot(GameManager gm, ExtraPetSlot slot)
    {
        string petId = ResolveSlotPetId(gm, slot);
        if (string.IsNullOrEmpty(petId))
        {
            return;
        }

        var prefab = AllEquipManager._instance.GetPet(petId);
        if (prefab == null)
        {
            LoggerInstance.Warning($"GetPet returned null for {petId}");
            return;
        }

        var go = ObjectPool._instance.GetObject(prefab);
        if (go == null)
        {
            LoggerInstance.Warning($"ObjectPool.GetObject returned null for {petId}");
            ReturnPetToWarehouseIfMissing(gm, petId);
            return;
        }

        var npc = go.GetComponent<NpcControl>();
        if (npc == null)
        {
            LoggerInstance.Warning($"Spawned object for {petId} has no NpcControl.");
            ReturnPetToWarehouseIfMissing(gm, petId);
            return;
        }

        npc.ChangeCompanyOrEnemy(0);
        if (npc.man != null)
        {
            npc.man.tempDontNeedPutRecycle = true;
        }
        npc.transform.position = gm.player.transform.position;
        int level = ParseLevel(petId);
        npc.UpdateStatesByLevel(level, true);

        var moving = go.GetComponent<MovingMode>();
        if (moving != null)
        {
            // All extra slots share the third native companion profile.
            moving.ChangePetfollowTarget(gm.player.transform, 3, null);
            moving.petFollowKind = MovingMode.PetFollowKind.isBattlePet3;
        }

        slot.Npc = npc;
        slot.PetId = petId;
        slot.Level = level;
        slot.IsDead = false;
        slot.RestCd = ComputeRestCooldown();
        slot.NextTryAt = 0f;
        RemoveFromWarehouseIfPresent(gm, petId);
        SetConfigPetId(slot, petId);
        ConfigStore.Save();
        if (MainUi._instance != null && MainUi._instance.battlePetUi_3 != null)
        {
            CreateExtraHud(slot);
        }
        if (slot.View != null)
        {
            UpdateExtraHud(slot);
        }
        LoggerInstance.Msg($"Spawned extra slot #{slot.SlotNumber}: {petId}, level={level}, moving={(moving != null)}");
    }

    private string ResolveSlotPetId(GameManager gm, ExtraPetSlot target)
    {
        var excluded = GetNativeActiveIds(gm);
        foreach (var other in _extraSlots)
        {
            if (other == target)
            {
                continue;
            }
            if (!string.IsNullOrEmpty(other.PetId))
            {
                excluded.Add(other.PetId);
            }
        }

        if (!string.IsNullOrEmpty(target.PetId) && !excluded.Contains(target.PetId)
            && AllEquipManager._instance != null
            && AllEquipManager._instance.GetPet(target.PetId) != null)
        {
            return target.PetId;
        }
        return null;
    }

    private void SetConfigPetId(ExtraPetSlot slot, string petId)
    {
        int index = slot.SlotNumber - 4;
        while (ConfigStore.Current.ExtraPetIds.Count <= index)
        {
            ConfigStore.Current.ExtraPetIds.Add("");
        }
        ConfigStore.Current.ExtraPetIds[index] = petId ?? "";
        slot.PetId = petId ?? "";
    }

    private void CycleSelectedExtraSlot(int direction)
    {
        if (_extraSlots.Count == 0)
        {
            return;
        }
        if (_selectedExtraSlotIndex < 0 || _selectedExtraSlotIndex >= _extraSlots.Count)
        {
            _selectedExtraSlotIndex = 0;
        }
        var gm = GameManager._instance;
        if (gm == null || gm.petList == null)
        {
            return;
        }
        var slot = _extraSlots[_selectedExtraSlotIndex];
        var excluded = GetNativeActiveIds(gm);
        foreach (var other in _extraSlots)
        {
            if (other == slot)
            {
                continue;
            }
            if (other.Npc != null && !string.IsNullOrEmpty(other.PetId))
            {
                excluded.Add(other.PetId);
            }
            else if (!string.IsNullOrEmpty(other.PetId))
            {
                excluded.Add(other.PetId);
            }
        }

        var candidates = new List<string>();
        for (int i = 0; i < gm.petList.Count; i++)
        {
            string id = gm.petList[i];
            if (!string.IsNullOrEmpty(id) && !excluded.Contains(id) && !candidates.Contains(id))
            {
                candidates.Add(id);
            }
        }
        if (!string.IsNullOrEmpty(slot.PetId) && !excluded.Contains(slot.PetId) && !candidates.Contains(slot.PetId))
        {
            candidates.Add(slot.PetId);
        }
        if (candidates.Count == 0)
        {
            LoggerInstance.Msg("No other undeployed pets to cycle to.");
            return;
        }
        string current = slot.PetId;
        int currentIndex = candidates.IndexOf(current);
        int nextIndex = currentIndex < 0
            ? 0
            : (currentIndex + direction + candidates.Count) % candidates.Count;
        string next = candidates[nextIndex];
        string oldId = slot.PetId;
        if (slot.Npc != null && oldId != next)
        {
            ReturnPetToWarehouseIfMissing(gm, oldId);
        }
        SetConfigPetId(slot, next);
        ConfigStore.Save();

        if (slot.Npc != null && oldId != next)
        {
            DespawnExtraSlot(slot, gm, returnPet: false);
        }
        slot.NextTryAt = 0f;
        LoggerInstance.Msg($"Extra slot #{slot.SlotNumber} page -> {next} ({nextIndex + 1}/{candidates.Count})");
    }

    private static HashSet<string> GetNativeActiveIds(GameManager gm)
    {
        var set = new HashSet<string>();
        if (gm.hasBattlePet_1 && !string.IsNullOrEmpty(gm.battlePetId_1)) set.Add(gm.battlePetId_1);
        if (gm.hasBattlePet_2 && !string.IsNullOrEmpty(gm.battlePetId_2)) set.Add(gm.battlePetId_2);
        if (gm.hasBattlePet_3 && !string.IsNullOrEmpty(gm.battlePetId_3)) set.Add(gm.battlePetId_3);
        return set;
    }

    private static int ParseLevel(string petId)
    {
        try
        {
            string[] parts = petId.Split('-');
            if (parts.Length > 2 && int.TryParse(parts[2], out int level))
            {
                return level;
            }
        }
        catch
        {
        }
        return 1;
    }

    private float ComputeRestCooldown()
    {
        int cdDown = 0;
        try
        {
            var stoneManager = StoneManager._instance;
            if (stoneManager != null)
            {
                // Extra slots reuse the third native slot's cooldown-reduction profile.
                cdDown = stoneManager.stoneModify_cdDown_3;
            }
        }
        catch
        {
        }
        return (100f - cdDown) * 30f / 100f;
    }

    private void MarkSlotDead(ExtraPetSlot slot)
    {
        slot.IsDead = true;
        LoggerInstance.Msg($"Extra slot #{slot.SlotNumber} ({slot.PetId}) died; rest cooldown={slot.RestCd:F2}s.");
    }

    private void TryReviveSlot(ExtraPetSlot slot, GameManager gm)
    {
        LoggerInstance.Msg($"Reviving extra slot #{slot.SlotNumber}: {slot.PetId}.");
        DespawnExtraSlot(slot, gm, returnPet: false);
        slot.IsDead = false;
        slot.NextTryAt = 0f;
        TrySpawnSlot(gm, slot);
    }

    public void OnNativeRecoverBattlePets(GameManager gm)
    {
        if (gm == null || !ConfigStore.Current.Enabled)
        {
            return;
        }
        foreach (var slot in _extraSlots)
        {
            if (string.IsNullOrEmpty(slot.PetId))
            {
                continue;
            }
            if (slot.IsDead)
            {
                slot.RestCd = 0f;
                LoggerInstance.Msg($"Recover: extra slot #{slot.SlotNumber} cooldown set to 0 for immediate revive.");
                continue;
            }
            if (slot.Npc == null)
            {
                slot.NextTryAt = 0f;
                continue;
            }
            try
            {
                var man = slot.Npc.man;
                if (man != null)
                {
                    man.EndAllDebuffEffect();
                    man.ClearBulletLeave();
                    man.UpdateHpAtBorn();
                }
                slot.Npc.Rebirth();
                LoggerInstance.Msg($"Recover: extra slot #{slot.SlotNumber} restored and cleansed.");
            }
            catch (Exception ex)
            {
                LoggerInstance.Warning($"Recover extra slot #{slot.SlotNumber}: {ex.Message}");
            }
        }
    }

    public void OnNativeMakeAllPetDie(GameManager gm)
    {
        if (gm == null || !ConfigStore.Current.Enabled)
        {
            return;
        }
        foreach (var slot in _extraSlots)
        {
            if (string.IsNullOrEmpty(slot.PetId) || slot.Npc == null)
            {
                continue;
            }
            if (slot.IsDead)
            {
                slot.RestCd = ComputeRestCooldown();
                LoggerInstance.Msg($"Recall: extra slot #{slot.SlotNumber} rest cooldown reset to {slot.RestCd:F2}s.");
            }
            else if (slot.Npc.man != null)
            {
                slot.Npc.man.ChangeState(Man.State.dead);
                LoggerInstance.Msg($"Recall: extra slot #{slot.SlotNumber} forced into dead state.");
            }
        }
    }

    private void DespawnAllExtraSlots(GameManager gm, bool returnPet)
    {
        foreach (var slot in _extraSlots)
        {
            DespawnExtraSlot(slot, gm, returnPet);
        }
    }

    private void DespawnExtraSlot(ExtraPetSlot slot, GameManager gm, bool returnPet)
    {
        if (returnPet && slot.Npc != null && gm != null)
        {
            ReturnPetToWarehouseIfMissing(gm, slot.PetId);
        }
        DestroyExtraHud(slot);
        if (slot.Npc != null)
        {
            try
            {
                ObjectPool._instance.PushObject(slot.Npc.gameObject);
            }
            catch (Exception ex)
            {
                LoggerInstance.Warning($"DespawnExtraSlot #{slot.SlotNumber}: {ex.Message}");
            }
        }
        slot.Npc = null;
        slot.IsDead = false;
        slot.RestCd = 0f;
    }

    private void RemoveFromWarehouseIfPresent(GameManager gm, string petId)
    {
        if (gm == null || string.IsNullOrEmpty(petId))
        {
            return;
        }
        int index = FindInWarehouse(gm, petId);
        if (index >= 0)
        {
            LoggerInstance.Msg($"Warehouse remove: {petId} (slot {index})");
            if (IsPetUiReady())
            {
                gm.PickPet(index);
            }
            else
            {
                gm.petList[index] = "";
            }
        }
    }

    private void ReturnPetToWarehouseIfMissing(GameManager gm, string petId)
    {
        if (gm == null || string.IsNullOrEmpty(petId) || IsNativeActive(gm, petId))
        {
            return;
        }
        if (FindInWarehouse(gm, petId) >= 0)
        {
            return;
        }
        LoggerInstance.Msg($"Warehouse return: {petId}");
        if (IsPetUiReady())
        {
            gm.StorePet(petId);
        }
        else if (gm.petList != null)
        {
            for (int i = 0; i < gm.petList.Count; i++)
            {
                if (string.IsNullOrEmpty(gm.petList[i]))
                {
                    gm.petList[i] = petId;
                    break;
                }
            }
        }
    }

    private void RecoverMissingPetsWhenDisabled(GameManager gm)
    {
        if (gm == null || gm.petList == null)
        {
            return;
        }
        foreach (var slot in _extraSlots)
        {
            if (string.IsNullOrEmpty(slot.PetId) || IsNativeActive(gm, slot.PetId))
            {
                continue;
            }
            if (FindInWarehouse(gm, slot.PetId) < 0)
            {
                LoggerInstance.Msg($"Recovering reserved pet {slot.PetId} back into warehouse.");
                ReturnPetToWarehouseIfMissing(gm, slot.PetId);
            }
        }
    }

    private static bool IsPetUiReady()
    {
        var ui = MainUi._instance;
        return ui != null && ui.battlePetUi_3 != null && ui.slot_battlePet_3 != null
            && ui.slots_petJar != null && ui.slots_petJar.Count > 0;
    }

    private static int FindInWarehouse(GameManager gm, string petId)
    {
        if (gm == null || gm.petList == null || string.IsNullOrEmpty(petId))
        {
            return -1;
        }
        for (int i = 0; i < gm.petList.Count; i++)
        {
            if (gm.petList[i] == petId)
            {
                return i;
            }
        }
        return -1;
    }

    private static bool IsNativeActive(GameManager gm, string petId)
    {
        if (gm == null || string.IsNullOrEmpty(petId))
        {
            return false;
        }
        return (gm.hasBattlePet_1 && gm.battlePetId_1 == petId)
            || (gm.hasBattlePet_2 && gm.battlePetId_2 == petId)
            || (gm.hasBattlePet_3 && gm.battlePetId_3 == petId);
    }

    private void CreateExtraHud(ExtraPetSlot slot)
    {
        DestroyExtraHud(slot);
        try
        {
            var ui = MainUi._instance;
            if (ui == null || ui.battlePetUi_3 == null)
            {
                return;
            }
            var source = ui.battlePetUi_3;
            var parent = source.transform.parent;
            if (_hudGridParentRt == null)
            {
                _hudGridParentRt = parent.GetComponent<RectTransform>();
            }
            var clone = UnityEngine.Object.Instantiate<GameObject>(source, parent);
            clone.name = $"battlePetUi_{slot.SlotNumber}";
            var view = new HudSlotView
            {
                SlotNumber = slot.SlotNumber,
                Root = clone
            };
            slot.View = view;

            var iconT = clone.transform.Find("image_battlePet_3");
            if (iconT != null)
            {
                iconT.name = $"image_battlePet_{slot.SlotNumber}";
                var icon = iconT.GetComponent<Image>();
                var sprite = FindPetBattleSprite(slot.PetId);
                if (icon != null && sprite != null)
                {
                    icon.sprite = sprite;
                }
                if (sprite == null)
                {
                    LoggerInstance.Warning($"Battle HUD sprite not found for {slot.PetId}; using cloned icon.");
                }
            }
            var hpT = clone.transform.Find("petHpBar_bg/petHpBar_3");
            if (hpT != null)
            {
                hpT.name = $"petHpBar_{slot.SlotNumber}";
                view.HpBar = hpT.GetComponent<Slider>();
            }
            var hpTextT = clone.transform.Find("text_battlePetHp_3");
            if (hpTextT != null)
            {
                hpTextT.name = $"text_battlePetHp_{slot.SlotNumber}";
                view.HpText = hpTextT.GetComponent<Text>();
            }
            var levelT = clone.transform.Find("text_battlePetLevel_3");
            if (levelT != null)
            {
                levelT.name = $"text_battlePetLevel_{slot.SlotNumber}";
                view.LevelText = levelT.GetComponent<Text>();
            }
            if (view.LevelText != null)
            {
                var hint = UnityEngine.Object.Instantiate<Text>(view.LevelText, clone.transform);
                hint.name = $"text_pageHint_{slot.SlotNumber}";
                hint.fontSize = 20;
                hint.text = "";
                var hintRt = hint.GetComponent<RectTransform>();
                if (hintRt != null)
                {
                    hintRt.anchoredPosition = new Vector2(0f, -86f);
                    hintRt.sizeDelta = new Vector2(300f, 42f);
                }
                hint.gameObject.SetActive(false);
                view.Hint = hint;
            }
            var dieT = clone.transform.Find("battlePetUi_die_3");
            if (dieT != null)
            {
                dieT.name = $"battlePetUi_die_{slot.SlotNumber}";
                view.Die = dieT.gameObject;
                var rebornT = dieT.Find("text_rebornCount_3");
                if (rebornT != null)
                {
                    rebornT.name = $"text_rebornCount_{slot.SlotNumber}";
                    view.RebornText = rebornT.GetComponent<Text>();
                }
            }
            clone.SetActive(false);
            LayoutRebuilder.ForceRebuildLayoutImmediate(parent.GetComponent<RectTransform>());
            LoggerInstance.Msg($"Extra HUD created for slot #{slot.SlotNumber}: {slot.PetId}");
        }
        catch (Exception ex)
        {
            LoggerInstance.Warning($"CreateExtraHud #{slot.SlotNumber} failed: {ex.Message}");
        }
    }

    private void UpdateExtraHud(ExtraPetSlot slot)
    {
        if (slot.View == null) return;
        try
        {
            var view = slot.View;
            if (view.LevelText != null)
            {
                view.LevelText.text = $"LV{slot.Level}";
            }
            if (slot.IsDead)
            {
                if (view.Die != null) view.Die.SetActive(true);
                if (view.RebornText != null)
                {
                    view.RebornText.text = Mathf.Max(0, Mathf.CeilToInt(slot.RestCd)).ToString();
                }
                return;
            }
            if (view.Die != null)
            {
                view.Die.SetActive(false);
            }
            if (slot.Npc == null) return;
            var man = slot.Npc.man;
            if (man != null)
            {
                if (view.HpBar != null)
                {
                    view.HpBar.maxValue = man.heath_max;
                    view.HpBar.value = man.currentHealth;
                }
                if (view.HpText != null)
                {
                    view.HpText.text = $"{Mathf.CeilToInt(man.currentHealth)}/{Mathf.CeilToInt(man.heath_max)}";
                }
            }
        }
        catch (Exception ex)
        {
            LoggerInstance.Warning($"UpdateExtraHud #{slot.SlotNumber}: {ex.Message}");
        }
    }

    private void DestroyExtraHud(ExtraPetSlot slot)
    {
        if (slot.View != null && slot.View.Root != null)
        {
            try
            {
                UnityEngine.Object.Destroy(slot.View.Root);
            }
            catch
            {
            }
        }
        slot.View = null;
    }

    public void OnSettleUiShown()
    {
        try
        {
            var gm = GameManager._instance;
            if (gm == null || !ConfigStore.Current.Enabled)
            {
                return;
            }
            _hudPage = 0;
            SettleExtraPets(gm);
            PrepareSettlementRows(gm);
        }
        catch (Exception ex)
        {
            LoggerInstance.Error($"SettleExtraPets: {ex}");
        }
    }

    private void SettleExtraPets(GameManager gm)
    {
        if (gm == null || !ConfigStore.Current.Enabled || gm.exp <= 0)
        {
            return;
        }
        float difficultyMultiplier = gm.difficulty switch
        {
            1 => 0.8f,
            3 => 1.2f,
            4 => 1.2f,
            5 => 1.5f,
            _ => 1.0f
        };
        int baseDifficultyExp = (int)((float)gm.exp * difficultyMultiplier);
        var json = JsonParser._instance;
        if (json == null)
        {
            return;
        }

        foreach (var slot in _extraSlots)
        {
            if (string.IsNullOrEmpty(slot.PetId))
            {
                continue;
            }
            try
            {
                string[] parts = slot.PetId.Split('-');
                if (parts.Length < 3)
                {
                    continue;
                }
                string baseName = parts[1];
                int level = int.Parse(parts[2], CultureInfo.InvariantCulture);
                float currentExp = parts.Length > 3
                    ? float.Parse(parts[3], CultureInfo.InvariantCulture)
                    : 0f;

                var info = json.GetPetInformationByName(baseName);
                float expRate = info.expRate;
                if (expRate <= 0f)
                {
                    LoggerInstance.Warning($"Settlement: no pet information for {slot.PetId} (base={baseName}).");
                    continue;
                }

                int bonusExp = 0;
                if (!string.IsNullOrEmpty(info.evolveName) && level > info.evolveLevel)
                {
                    bool eligible = true;
                    if (info.name == "lover2")
                    {
                        var stoneManager = StoneManager._instance;
                        eligible = stoneManager != null && (int)stoneManager.personalStone_1 == 9;
                    }
                    if (eligible)
                    {
                        for (int j = info.evolveLevel - 1; j < level - 1; j++)
                        {
                            bonusExp += (int)(Mathf.Pow(1.1f, (float)j) * 100f * expRate);
                        }
                    }
                }

                float totalGain = (float)(baseDifficultyExp + bonusExp);
                float step = totalGain / 200f;
                for (int i = 0; i < 200; i++)
                {
                    currentExp += step;
                }
                float maxExp = Mathf.Pow(1.1f, (float)(level - 1)) * 100f * expRate;
                while (currentExp >= maxExp)
                {
                    currentExp -= maxExp;
                    level++;
                    maxExp = Mathf.Pow(1.1f, (float)(level - 1)) * 100f * expRate;
                }

                int storedExp = (int)currentExp;
                string newId = $"{parts[0]}-{baseName}-{level}-{storedExp}";
                LoggerInstance.Msg($"Settlement extra #{slot.SlotNumber}: {slot.PetId} -> {newId} (exp={gm.exp}, difficulty=x{difficultyMultiplier}, baseGain={baseDifficultyExp}, evolveBonus={bonusExp}, expRate={expRate})");
                if (newId == slot.PetId)
                {
                    continue;
                }
                DespawnExtraSlot(slot, gm, returnPet: false);
                slot.PetId = newId;
                slot.Level = level;
                SetConfigPetId(slot, newId);
                ConfigStore.Save();
                slot.NextTryAt = 0f;
                TrySpawnSlot(gm, slot);
            }
            catch (Exception ex)
            {
                LoggerInstance.Warning($"Settlement extra #{slot.SlotNumber} failed: {ex.Message}");
            }
        }
    }

    private void UpdateSettlementVisibility(GameManager gm)
    {
        if (gm != null && gm.isSettleUiOn)
        {
            _settlementActive = true;
            ApplySettlementPage(gm);
        }
        else if (_settlementActive)
        {
            CleanupSettlementRows();
        }
    }

    private void PrepareSettlementRows(GameManager gm)
    {
        var ui = MainUi._instance;
        if (gm == null || ui == null || ui.settle_battlePet_3 == null)
        {
            return;
        }
        _settlementActive = true;
        EnsureSettlementSourceLayout(ui);
        EnsureSettlementHint(ui);
        foreach (var slot in _extraSlots)
        {
            if (slot.Npc == null && string.IsNullOrEmpty(slot.PetId))
            {
                continue;
            }
            if (slot.SettlementRow == null)
            {
                CreateSettlementRow(ui, slot);
            }
            PopulateSettlementRow(slot);
        }
        ApplySettlementPage(gm);
    }

    private void EnsureSettlementHint(MainUi ui)
    {
        if (_settleHint != null || ui == null || ui.text_settle_battlePetLevel_3 == null)
        {
            return;
        }
        try
        {
            var hint = UnityEngine.Object.Instantiate<Text>(ui.text_settle_battlePetLevel_3,
                ui.settle_battlePet_3.transform);
            hint.name = "text_settlePageHint";
            hint.fontSize = 22;
            hint.text = "按 T 显示下一页";
            var rt = hint.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchoredPosition = new Vector2(0f, -96f);
                rt.sizeDelta = new Vector2(380f, 44f);
            }
            hint.gameObject.SetActive(false);
            _settleHint = hint;
        }
        catch (Exception ex)
        {
            LoggerInstance.Warning($"EnsureSettlementHint: {ex.Message}");
        }
    }

    private void EnsureSettlementSourceLayout(MainUi ui)
    {
        if (_settlementPositionsCaptured || ui == null || ui.settle_battlePet_1 == null
            || ui.settle_battlePet_2 == null || ui.settle_battlePet_3 == null)
        {
            return;
        }
        var r1 = ui.settle_battlePet_1.GetComponent<RectTransform>();
        var r2 = ui.settle_battlePet_2.GetComponent<RectTransform>();
        var r3 = ui.settle_battlePet_3.GetComponent<RectTransform>();
        if (r1 == null || r2 == null || r3 == null)
        {
            return;
        }
        _settlePos1 = r1.anchoredPosition;
        _settlePos2 = r2.anchoredPosition;
        _settlePos3 = r3.anchoredPosition;
        _settleParentRt = r1.transform.parent.GetComponent<RectTransform>();
        _settleHasLayoutGroup = _settleParentRt != null
            && (_settleParentRt.GetComponent<GridLayoutGroup>() != null
                || _settleParentRt.GetComponent<VerticalLayoutGroup>() != null
                || _settleParentRt.GetComponent<HorizontalLayoutGroup>() != null);
        _settlementPositionsCaptured = true;
    }

    private void CreateSettlementRow(MainUi ui, ExtraPetSlot slot)
    {
        try
        {
            var source = ui.settle_battlePet_3;
            var clone = UnityEngine.Object.Instantiate<GameObject>(source, source.transform.parent);
            clone.name = $"settle_battlePet_{slot.SlotNumber}";
            var image = FindClonedComponent(source, clone, ui.image_settle_battlePet_3);
            var nameText = FindClonedComponent(source, clone, ui.text_settle_battlePetName_3);
            var levelText = FindClonedComponent(source, clone, ui.text_settle_battlePetLevel_3);
            var expText = FindClonedComponent(source, clone, ui.text_settle_battlePetExp_3);
            var slider = FindClonedComponent(source, clone, ui.slider_settle_battlePet_3);
            slot.SettlementRow = clone;
            slot.SettlementImage = image;
            slot.SettlementName = nameText;
            slot.SettlementLevel = levelText;
            slot.SettlementExp = expText;
            slot.SettlementSlider = slider;
            clone.SetActive(false);
            LoggerInstance.Msg($"Extra settlement row created for slot #{slot.SlotNumber}");
        }
        catch (Exception ex)
        {
            LoggerInstance.Warning($"CreateSettlementRow #{slot.SlotNumber}: {ex.Message}");
        }
    }

    private static T FindClonedComponent<T>(GameObject sourceRoot, GameObject cloneRoot, T sourceComponent)
        where T : Component
    {
        if (sourceRoot == null || cloneRoot == null || sourceComponent == null)
        {
            return null;
        }
        var indices = new List<int>();
        Transform cur = sourceComponent.transform;
        Transform root = sourceRoot.transform;
        while (cur != null && cur != root)
        {
            indices.Add(cur.GetSiblingIndex());
            cur = cur.parent;
        }
        if (cur != root)
        {
            return null;
        }
        Transform target = cloneRoot.transform;
        for (int i = indices.Count - 1; i >= 0; i--)
        {
            if (indices[i] >= target.childCount)
            {
                return null;
            }
            target = target.GetChild(indices[i]);
        }
        return target.GetComponent<T>();
    }

    private void PopulateSettlementRow(ExtraPetSlot slot)
    {
        if (slot.SettlementRow == null || string.IsNullOrEmpty(slot.PetId))
        {
            return;
        }
        try
        {
            string[] parts = slot.PetId.Split('-');
            if (parts.Length < 3)
            {
                return;
            }
            string baseName = parts[1];
            int level = int.Parse(parts[2], CultureInfo.InvariantCulture);
            int exp = parts.Length > 3 ? int.Parse(parts[3], CultureInfo.InvariantCulture) : 0;
            float expRate = 1f;
            var json = JsonParser._instance;
            if (json != null)
            {
                var info = json.GetPetInformationByName(baseName);
                if (info.expRate > 0f) expRate = info.expRate;
            }
            float maxExp = Mathf.Pow(1.1f, (float)(level - 1)) * 100f * expRate;
            if (slot.SettlementName != null) slot.SettlementName.text = GetLocalizedPetName(baseName);
            if (slot.SettlementLevel != null) slot.SettlementLevel.text = $"LV{level}";
            if (slot.SettlementExp != null)
            {
                slot.SettlementExp.text = $"经验值 {exp}/{maxExp.ToString("0.###", CultureInfo.InvariantCulture)}";
            }
            if (slot.SettlementSlider != null)
            {
                slot.SettlementSlider.minValue = 0f;
                slot.SettlementSlider.maxValue = maxExp;
                slot.SettlementSlider.value = exp;
            }
            if (slot.SettlementImage != null)
            {
                var sprite = FindPetBattleSprite(slot.PetId);
                if (sprite != null) slot.SettlementImage.sprite = sprite;
            }
        }
        catch (Exception ex)
        {
            LoggerInstance.Warning($"PopulateSettlementRow #{slot.SlotNumber}: {ex.Message}");
        }
    }

    private static string GetLocalizedPetName(string baseName)
    {
        try
        {
            var json = JsonParser._instance;
            if (json != null && json.itemDescriptionList != null)
            {
                string wanted = "pet-" + baseName;
                for (int i = 0; i < json.itemDescriptionList.Count; i++)
                {
                    var item = json.itemDescriptionList[i];
                    if (!string.IsNullOrEmpty(item.name) && (item.id == wanted || item.id == baseName))
                    {
                        return item.name;
                    }
                }
            }
        }
        catch
        {
        }
        return baseName;
    }

    private void ApplySettlementPage(GameManager gm)
    {
        try
        {
            var ui = MainUi._instance;
            if (gm == null || ui == null || ui.settle_battlePet_3 == null)
            {
                return;
            }
            if (!_settlementPositionsCaptured)
            {
                EnsureSettlementSourceLayout(ui);
            }
            int pageSize = GetPageSize();
            int total = 3 + _extraSlots.Count;
            int pageCount = Mathf.Max(1, Mathf.CeilToInt(total / (float)pageSize));
            if (_hudPage >= pageCount) _hudPage = 0;
            int startSlot = _hudPage * pageSize + 1;
            float stepX = _settlementPositionsCaptured ? _settlePos2.x - _settlePos1.x : 0f;
            float stepY = _settlementPositionsCaptured ? _settlePos2.y - _settlePos1.y : 0f;
            if (_settlementPositionsCaptured && Mathf.Abs(stepY) < 0.01f)
            {
                stepY = _settlePos3.y - _settlePos2.y;
            }
            bool changed = false;
            GameObject lastVisibleRow = null;
            for (int slotNumber = 1; slotNumber <= total; slotNumber++)
            {
                GameObject row = null;
                bool present = false;
                if (slotNumber == 1)
                {
                    row = ui.settle_battlePet_1;
                    present = gm.hasBattlePet_1;
                }
                else if (slotNumber == 2)
                {
                    row = ui.settle_battlePet_2;
                    present = gm.hasBattlePet_2;
                }
                else if (slotNumber == 3)
                {
                    row = ui.settle_battlePet_3;
                    present = gm.hasBattlePet_3;
                }
                else
                {
                    int extraIndex = slotNumber - 4;
                    if (extraIndex >= 0 && extraIndex < _extraSlots.Count)
                    {
                        row = _extraSlots[extraIndex].SettlementRow;
                        present = row != null;
                    }
                }
                if (row == null)
                {
                    continue;
                }
                bool active = present && slotNumber >= startSlot && slotNumber < startSlot + pageSize;
                changed |= SetUiActive(row, active);
                if (active)
                {
                    lastVisibleRow = row;
                }
                if (active && !_settleHasLayoutGroup && _settlementPositionsCaptured)
                {
                    var rt = row.GetComponent<RectTransform>();
                    if (rt != null)
                    {
                        int pageIndex = slotNumber - startSlot;
                        rt.anchoredPosition = _settlePos1 + new Vector2(stepX * pageIndex, stepY * pageIndex);
                    }
                }
            }
            if (_settleHint != null)
            {
                if (pageCount > 1 && lastVisibleRow != null)
                {
                    if (_settleHintParent != lastVisibleRow)
                    {
                        _settleHint.transform.SetParent(lastVisibleRow.transform, false);
                        var ht = _settleHint.GetComponent<RectTransform>();
                        if (ht != null)
                        {
                            ht.anchoredPosition = new Vector2(0f, -96f);
                            ht.sizeDelta = new Vector2(380f, 44f);
                        }
                        _settleHintParent = lastVisibleRow;
                    }
                    _settleHint.text = "按 T 显示下一页";
                    SetUiActive(_settleHint.gameObject, true);
                }
                else
                {
                    SetUiActive(_settleHint.gameObject, false);
                    _settleHintParent = null;
                }
            }
            if (changed && _settleHasLayoutGroup && _settleParentRt != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_settleParentRt);
            }
        }
        catch (Exception ex)
        {
            LoggerInstance.Warning($"ApplySettlementPage: {ex.Message}");
        }
    }

    private void CleanupSettlementRows()
    {
        foreach (var slot in _extraSlots)
        {
            if (slot.SettlementRow != null)
            {
                try
                {
                    UnityEngine.Object.Destroy(slot.SettlementRow);
                }
                catch
                {
                }
            }
            slot.SettlementRow = null;
            slot.SettlementImage = null;
            slot.SettlementName = null;
            slot.SettlementLevel = null;
            slot.SettlementExp = null;
            slot.SettlementSlider = null;
        }
        if (_settleHint != null)
        {
            try
            {
                UnityEngine.Object.Destroy(_settleHint.gameObject);
            }
            catch
            {
            }
        }
        _settleHint = null;
        _settleHintParent = null;
        var ui = MainUi._instance;
        if (ui != null && _settlementPositionsCaptured && !_settleHasLayoutGroup)
        {
            try
            {
                if (ui.settle_battlePet_1 != null)
                    ui.settle_battlePet_1.GetComponent<RectTransform>().anchoredPosition = _settlePos1;
                if (ui.settle_battlePet_2 != null)
                    ui.settle_battlePet_2.GetComponent<RectTransform>().anchoredPosition = _settlePos2;
                if (ui.settle_battlePet_3 != null)
                    ui.settle_battlePet_3.GetComponent<RectTransform>().anchoredPosition = _settlePos3;
            }
            catch
            {
            }
        }
        _settlementPositionsCaptured = false;
        _settleParentRt = null;
        _settlementActive = false;
    }

    public void OnSlotUpdateEnter(Slot slot)
    {
        if (slot == null)
        {
            return;
        }
        IntPtr ptr = slot.m_CachedPtr;
        if (ptr == IntPtr.Zero)
        {
            return;
        }
        foreach (var extra in _extraSlots)
        {
            if (extra.WarehouseSlot != null && extra.WarehouseSlot.m_CachedPtr == ptr)
            {
                _activeExtraSlotUpdate = extra;
                _activeExtraSlotPtr = ptr;
                return;
            }
        }
    }

    public void OnSlotUpdateExit(Slot slot)
    {
        if (slot != null && slot.m_CachedPtr == _activeExtraSlotPtr)
        {
            _activeExtraSlotUpdate = null;
            _activeExtraSlotPtr = IntPtr.Zero;
        }
    }

    public bool TryRedirectChangeBattlePet(GameManager gm, string petId, int slotNum)
    {
        if (_activeExtraSlotUpdate == null || slotNum != 3)
        {
            return false;
        }
        HandleExtraTargetDrop(gm, _activeExtraSlotUpdate, petId);
        return true;
    }

    public bool TryRedirectClearBattlePet(GameManager gm, int slotNum)
    {
        if (_activeExtraSlotUpdate == null || slotNum != 3)
        {
            return false;
        }
        HandleExtraSourceClear(gm, _activeExtraSlotUpdate);
        return true;
    }

    private void HandleExtraTargetDrop(GameManager gm, ExtraPetSlot slot, string petId)
    {
        if (string.IsNullOrEmpty(petId))
        {
            HandleExtraSourceClear(gm, slot);
            return;
        }
        if (gm == null)
        {
            return;
        }
        var nativeIds = GetNativeActiveIds(gm);
        if (nativeIds.Contains(petId))
        {
            LoggerInstance.Warning($"Rejected drop of native active pet {petId} into extra slot #{slot.SlotNumber}.");
            SyncExtraWarehouseSlot(slot, forceClear: true);
            return;
        }
        foreach (var other in _extraSlots)
        {
            if (other != slot && other.PetId == petId)
            {
                LoggerInstance.Warning($"Rejected duplicate drop of {petId} into extra slot #{slot.SlotNumber}.");
                SyncExtraWarehouseSlot(slot, forceClear: true);
                return;
            }
        }

        string oldId = slot.PetId;
        if (oldId == petId && slot.Npc != null)
        {
            return;
        }

        if (slot.Npc != null)
        {
            DespawnExtraSlot(slot, gm, returnPet: false);
        }
        if (!string.IsNullOrEmpty(oldId) && oldId != petId)
        {
            ReturnPetToWarehouseIfMissing(gm, oldId);
        }
        SetConfigPetId(slot, petId);
        ConfigStore.Save();
        slot.NextTryAt = 0f;
        TrySpawnSlot(gm, slot);
        LoggerInstance.Msg($"Warehouse -> extra slot #{slot.SlotNumber}: {petId}");
    }

    private void HandleExtraSourceClear(GameManager gm, ExtraPetSlot slot)
    {
        string oldId = slot.PetId;
        DespawnExtraSlot(slot, gm, returnPet: false);
        SetConfigPetId(slot, "");
        ConfigStore.Save();
        slot.NextTryAt = 0f;
        LoggerInstance.Msg($"Extra slot #{slot.SlotNumber} cleared by game drag; {oldId} was moved by the destination slot.");
    }

    private void EnsureExtraWarehouseSlots(MainUi ui)
    {
        if (ui == null || ui.slot_battlePet_3 == null)
        {
            return;
        }
        foreach (var slot in _extraSlots)
        {
            if (slot.WarehouseSlot != null)
            {
                continue;
            }
            try
            {
                var sourceSlot = ui.slot_battlePet_3;
                var sourcePanel = sourceSlot.transform.parent;
                var clonePanel = UnityEngine.Object.Instantiate<GameObject>(
                    sourcePanel.gameObject, sourcePanel.parent);
                clonePanel.name = $"slot_battlePet{slot.SlotNumber}";
                Transform petSlotTransform = clonePanel.transform.Find("slot_battlePet_3");
                if (petSlotTransform == null)
                {
                    UnityEngine.Object.Destroy(clonePanel);
                    LoggerInstance.Warning($"Extra warehouse panel #{slot.SlotNumber}: child slot_battlePet_3 not found.");
                    continue;
                }
                petSlotTransform.name = $"slot_battlePet_{slot.SlotNumber}";
                var component = petSlotTransform.GetComponent<Slot>();
                if (component == null)
                {
                    UnityEngine.Object.Destroy(clonePanel);
                    continue;
                }
                component.slotFunction = Slot.SlotFunction.battlePet_3;
                component.ClearSlot();
                RelabelWarehousePanel(clonePanel, slot.SlotNumber);
                clonePanel.SetActive(false);
                slot.WarehouseSlot = component;
                slot.WarehousePanel = clonePanel;
                LoggerInstance.Msg($"Extra warehouse panel created: slot #{slot.SlotNumber}");
            }
            catch (Exception ex)
            {
                LoggerInstance.Warning($"EnsureExtraWarehouseSlots #{slot.SlotNumber}: {ex.Message}");
            }
        }
    }

    private static void RelabelWarehousePanel(GameObject panel, int slotNumber)
    {
        try
        {
            var texts = panel.GetComponentsInChildren<Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                var text = texts[i];
                if (text != null && !string.IsNullOrEmpty(text.text) && text.text.StartsWith("出战"))
                {
                    text.text = $"出战-{slotNumber}";
                    return;
                }
            }
        }
        catch
        {
        }
    }

    private void SyncExtraWarehouseSlot(ExtraPetSlot slot, bool forceClear = false)
    {
        if (slot.WarehouseSlot == null)
        {
            return;
        }
        try
        {
            bool shouldShow = !forceClear && slot.Npc != null && !string.IsNullOrEmpty(slot.PetId);
            if (shouldShow)
            {
                if (!slot.WarehouseSlot.hasItem || slot.WarehouseSlot.id != slot.PetId)
                {
                    slot.WarehouseSlot.PutInSlot(slot.PetId);
                }
            }
            else if (slot.WarehouseSlot.hasItem || !string.IsNullOrEmpty(slot.WarehouseSlot.id))
            {
                slot.WarehouseSlot.ClearSlot();
            }
        }
        catch (Exception ex)
        {
            LoggerInstance.Warning($"SyncExtraWarehouseSlot #{slot.SlotNumber}: {ex.Message}");
        }
    }

    private void ApplyWarehousePage(MainUi ui)
    {
        if (ui == null || ui.slot_battlePet_3 == null)
        {
            return;
        }
        EnsureExtraWarehouseSlots(ui);
        int pageSize = GetPageSize();
        int total = 3 + _extraSlots.Count;
        int pageCount = Mathf.Max(1, Mathf.CeilToInt(total / (float)pageSize));
        if (_hudPage >= pageCount)
        {
            _hudPage = 0;
        }
        int startSlot = _hudPage * pageSize + 1;
        if (!_warehousePositionsCaptured && ui.slot_battlePet_1 != null
            && ui.slot_battlePet_2 != null && ui.slot_battlePet_3 != null)
        {
            var p1 = ui.slot_battlePet_1.transform.parent.GetComponent<RectTransform>();
            var p2 = ui.slot_battlePet_2.transform.parent.GetComponent<RectTransform>();
            var p3 = ui.slot_battlePet_3.transform.parent.GetComponent<RectTransform>();
            if (p1 != null && p2 != null && p3 != null)
            {
                _warehousePos1 = p1.anchoredPosition;
                _warehousePos2 = p2.anchoredPosition;
                _warehousePos3 = p3.anchoredPosition;
                _warehousePositionsCaptured = true;
            }
        }
        float stepX = _warehousePositionsCaptured ? _warehousePos2.x - _warehousePos1.x : 0f;
        float stepY = _warehousePositionsCaptured ? _warehousePos2.y - _warehousePos1.y : 0f;
        if (_warehousePositionsCaptured && Mathf.Abs(stepY) < 0.01f)
        {
            stepY = _warehousePos3.y - _warehousePos2.y;
        }
        bool changed = false;
        RectTransform parentRt = null;
        for (int slotNumber = 1; slotNumber <= total; slotNumber++)
        {
            GameObject root = null;
            if (slotNumber == 1) root = ui.slot_battlePet_1 != null ? ui.slot_battlePet_1.transform.parent.gameObject : null;
            else if (slotNumber == 2) root = ui.slot_battlePet_2 != null ? ui.slot_battlePet_2.transform.parent.gameObject : null;
            else if (slotNumber == 3) root = ui.slot_battlePet_3.transform.parent.gameObject;
            else
            {
                int extraIndex = slotNumber - 4;
                if (extraIndex >= 0 && extraIndex < _extraSlots.Count)
                {
                    root = _extraSlots[extraIndex].WarehousePanel;
                }
            }
            if (root == null)
            {
                continue;
            }
            if (parentRt == null)
            {
                parentRt = root.transform.parent.GetComponent<RectTransform>();
            }
            bool active = slotNumber >= startSlot && slotNumber < startSlot + pageSize;
            changed |= SetUiActive(root, active);
            if (active && _warehousePositionsCaptured)
            {
                var panelRt = root.GetComponent<RectTransform>();
                if (panelRt != null)
                {
                    int pageIndex = slotNumber - startSlot;
                    panelRt.anchoredPosition = _warehousePos1 + new Vector2(stepX * pageIndex, stepY * pageIndex);
                }
            }
        }
        foreach (var slot in _extraSlots)
        {
            SyncExtraWarehouseSlot(slot);
        }
        if (changed && parentRt != null)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(parentRt);
        }
    }

    private void EnsureNativeViews(MainUi ui)
    {
        for (int i = 1; i <= 3; i++)
        {
            if (_nativeViews[i] == null)
            {
                _nativeViews[i] = new HudSlotView
                {
                    SlotNumber = i,
                    Root = i == 1 ? ui.battlePetUi_1 : (i == 2 ? ui.battlePetUi_2 : ui.battlePetUi_3)
                };
            }
            if (_nativeViews[i].Root == null || _nativeViews[i].Hint != null)
            {
                continue;
            }
            Text template = i == 1 ? ui.text_battlePetLevel_1 : (i == 2 ? ui.text_battlePetLevel_2 : ui.text_battlePetLevel_3);
            if (template == null)
            {
                continue;
            }
            var hint = UnityEngine.Object.Instantiate<Text>(template, _nativeViews[i].Root.transform);
            hint.name = $"text_pageHint_{i}";
            hint.fontSize = 20;
            hint.text = "";
            var hintRt = hint.GetComponent<RectTransform>();
            if (hintRt != null)
            {
                hintRt.anchoredPosition = new Vector2(0f, -86f);
                hintRt.sizeDelta = new Vector2(300f, 42f);
            }
            hint.gameObject.SetActive(false);
            _nativeViews[i].Hint = hint;
        }
    }

    private HudSlotView GetSlotView(int slotNumber)
    {
        if (slotNumber >= 1 && slotNumber <= 3)
        {
            return _nativeViews[slotNumber];
        }
        int extraIndex = slotNumber - 4;
        if (extraIndex >= 0 && extraIndex < _extraSlots.Count)
        {
            return _extraSlots[extraIndex].View;
        }
        return null;
    }

    private bool IsSlotPresent(GameManager gm, int slotNumber)
    {
        if (slotNumber == 1) return gm.hasBattlePet_1;
        if (slotNumber == 2) return gm.hasBattlePet_2;
        if (slotNumber == 3) return gm.hasBattlePet_3;
        int extraIndex = slotNumber - 4;
        return extraIndex >= 0 && extraIndex < _extraSlots.Count && _extraSlots[extraIndex].Npc != null;
    }

    private void ApplyHudPage(GameManager gm)
    {
        try
        {
            var ui = MainUi._instance;
            if (ui == null)
            {
                return;
            }
            if (_hudGridParentRt == null && ui.battlePetUi_3 != null && ui.battlePetUi_3.transform.parent != null)
            {
                _hudGridParentRt = ui.battlePetUi_3.transform.parent.GetComponent<RectTransform>();
            }
            EnsureNativeViews(ui);

            int pageSize = GetPageSize();
            int total = 3 + _extraSlots.Count;
            int pageCount = Mathf.Max(1, Mathf.CeilToInt(total / (float)pageSize));
            if (_hudPage >= pageCount)
            {
                _hudPage = 0;
            }
            int startSlot = _hudPage * pageSize + 1;
            var visible = new List<int>();
            for (int slotNumber = startSlot; slotNumber < startSlot + pageSize && slotNumber <= total; slotNumber++)
            {
                if (IsSlotPresent(gm, slotNumber))
                {
                    visible.Add(slotNumber);
                }
            }

            bool changed = false;
            for (int slotNumber = 1; slotNumber <= total; slotNumber++)
            {
                var view = GetSlotView(slotNumber);
                if (view == null)
                {
                    continue;
                }
                bool active = visible.Contains(slotNumber);
                bool isLastVisible = active && visible.Count > 0 && slotNumber == visible[visible.Count - 1];
                if (view.Root != null)
                {
                    changed |= SetUiActive(view.Root, active);
                }
                if (view.Hint != null)
                {
                    SetUiActive(view.Hint.gameObject, isLastVisible);
                }
            }
            if (visible.Count > 0)
            {
                var lastView = GetSlotView(visible[visible.Count - 1]);
                if (lastView != null && lastView.Hint != null)
                {
                    lastView.Hint.text = $"第{_hudPage + 1}/{pageCount}页 [T]翻页";
                }
            }
            if (changed && _hudGridParentRt != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_hudGridParentRt);
            }
            ApplyWarehousePage(ui);
        }
        catch (Exception ex)
        {
            LoggerInstance.Warning($"ApplyHudPage: {ex.Message}");
        }
    }

    private static bool SetUiActive(GameObject go, bool active)
    {
        if (go == null || go.activeSelf == active)
        {
            return false;
        }
        go.SetActive(active);
        return true;
    }

    public override void OnApplicationQuit()
    {
        try
        {
            var gm = GameManager._instance;
            if (gm != null)
            {
                foreach (var slot in _extraSlots)
                {
                    if (slot.Npc != null)
                    {
                        ReturnPetToWarehouseIfMissing(gm, slot.PetId);
                    }
                }
            }
        }
        catch
        {
        }
    }

    private static Sprite FindPetBattleSprite(string petId)
    {
        string[] parts = petId.Split('-');
        string baseName = parts.Length >= 2 ? parts[0] + "-" + parts[1] : petId;
        string wanted = baseName + "-battle";
        try
        {
            var all = Resources.FindObjectsOfTypeAll<Sprite>();
            for (int i = 0; i < all.Length; i++)
            {
                var sprite = all[i];
                if (sprite != null && sprite.name == wanted)
                {
                    return sprite;
                }
            }
        }
        catch
        {
        }
        return null;
    }

    private void LogStatus(GameManager gm)
    {
        int nativeCount = (gm.hasBattlePet_1 ? 1 : 0) + (gm.hasBattlePet_2 ? 1 : 0) + (gm.hasBattlePet_3 ? 1 : 0);
        var sb = new StringBuilder();
        sb.Append($"Status: native={nativeCount}, extra=[");
        for (int i = 0; i < _extraSlots.Count; i++)
        {
            var slot = _extraSlots[i];
            if (i > 0) sb.Append("; ");
            if (slot.Npc == null)
            {
                sb.Append($"#{slot.SlotNumber} empty");
            }
            else
            {
                float dist = Vector2.Distance(
                    new Vector2(gm.player.transform.position.x, gm.player.transform.position.y),
                    new Vector2(slot.Npc.transform.position.x, slot.Npc.transform.position.y));
                sb.Append($"#{slot.SlotNumber} {slot.PetId} dist={dist:F2}");
            }
        }
        sb.Append("]");
        LoggerInstance.Msg(sb.ToString());
    }

    private void DumpUi()
    {
        try
        {
            var ui = MainUi._instance;
            if (ui == null)
            {
                return;
            }
            LoggerInstance.Msg("===== UI HIERARCHY BEGIN =====");
            if (ui.slot_battlePet_3 != null)
            {
                Transform cur = ui.slot_battlePet_3.transform;
                for (int depth = 0; cur != null && depth < 5; depth++, cur = cur.parent)
                {
                    var rtCur = cur.GetComponent<RectTransform>();
                    LoggerInstance.Msg($"ANCESTOR[{depth}] {cur.name} parent={(cur.parent != null ? cur.parent.name : "null")} children={cur.childCount} anchored={(rtCur != null ? rtCur.anchoredPosition.ToString() : "null")} active={cur.gameObject.activeSelf}");
                    for (int c = 0; c < cur.childCount; c++)
                    {
                        var child = cur.GetChild(c);
                        LoggerInstance.Msg($"  CHILD[{depth}] {child.name} active={child.gameObject.activeSelf}");
                    }
                }
            }
            DumpNode(ui.battlePetUi_1 != null ? ui.battlePetUi_1.transform : null, "native1", 0);
            DumpNode(ui.battlePetUi_2 != null ? ui.battlePetUi_2.transform : null, "native2", 0);
            DumpNode(ui.battlePetUi_3 != null ? ui.battlePetUi_3.transform : null, "native3", 0);
            foreach (var slot in _extraSlots)
            {
                if (slot.View != null && slot.View.Root != null)
                {
                    DumpNode(slot.View.Root.transform, $"extra{slot.SlotNumber}", 0);
                }
            }
            LoggerInstance.Msg("===== UI HIERARCHY END =====");
        }
        catch (Exception ex)
        {
            LoggerInstance.Warning($"DumpUi failed: {ex.Message}");
        }
    }

    private void DumpNode(Transform t, string label, int depth)
    {
        if (t == null || depth > 4)
        {
            return;
        }
        string indent = new string(' ', depth * 2);
        string extra = "";
        try
        {
            var rt = t.GetComponent<RectTransform>();
            if (rt != null)
            {
                extra += $" anchored={rt.anchoredPosition} size={rt.sizeDelta}";
            }
            var img = t.GetComponent<Image>();
            if (img != null)
            {
                extra += $" image={(img.sprite != null ? img.sprite.name : "null")}";
            }
            var slider = t.GetComponent<Slider>();
            if (slider != null)
            {
                extra += $" slider={slider.value:F2}/{slider.maxValue:F2}";
            }
            var text = t.GetComponent<Text>();
            if (text != null)
            {
                extra += $" text=\"{text.text}\"";
            }
        }
        catch
        {
        }
        LoggerInstance.Msg($"UI {indent}{label}/{t.name} active={t.gameObject.activeSelf}{extra}");
        for (int i = 0; i < t.childCount; i++)
        {
            DumpNode(t.GetChild(i), label, depth + 1);
        }
    }
}
