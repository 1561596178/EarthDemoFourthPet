using Il2Cpp;
using UnityEngine;
using UnityEngine.UI;

namespace EarthDemoFourthPet;

internal sealed class ExtraPetSlot
{
    public int SlotNumber;
    public string PetId = "";
    public int Level = 1;
    public float NextTryAt;
    public bool IsDead;
    public float RestCd;
    public NpcControl Npc;
    public HudSlotView View;
    public Slot WarehouseSlot;
    public GameObject WarehousePanel;
    public GameObject SettlementRow;
    public Image SettlementImage;
    public Text SettlementName;
    public Text SettlementLevel;
    public Text SettlementExp;
    public Slider SettlementSlider;
}

internal sealed class HudSlotView
{
    public int SlotNumber;
    public GameObject Root;
    public Text Hint;
    public Slider HpBar;
    public Text HpText;
    public Text LevelText;
    public GameObject Die;
    public Text RebornText;
}
