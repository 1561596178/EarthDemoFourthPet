# Changelog

## 0.8.1

- Removed automatic filling of empty extra pet slots from the warehouse.
- Empty slots stay empty until the player drags a pet in or explicitly uses `F8`.
- Removed the `AutoPick` config option (legacy configs are still readable).

## 0.8.0

- Aligned extra-slot revive cooldowns with the original game's
  `30 × (100 - stoneModify_cdDown_3) / 100` formula.
- Hooked original recover/recall flows (`RecoverBattlePet`, `MakeAllPetDie`).
- Kept the settlement-page "press T for next page" hint.

## 0.7.1

- Added the "按 T 显示下一页" hint to the settlement page.

## 0.7.0

- Added cloned settlement rows for extra slots and shared `T` paging.

## 0.6.0

- Added extra-slot experience settlement using the original game's
  difficulty multiplier, level threshold, and evolution-bonus rules.

## 0.5.0

- Added full warehouse drag/drop support for cloned extra deploy panels.
- Synchronized warehouse inventory moves with the original pet list.

## 0.4.0

- Refactored from a single fourth pet into a generic `ExtraPetSlot` list.
- Made HUD paging automatic based on total slots and `PageSize`.

## 0.3.0

- Changed the HUD to two pets per page, switched with `T`.

## 0.2.x

- Added a cloned fourth HUD slot, paging controls, and inventory helpers.

## 0.1.0

- First proof of concept: spawn and follow a fourth pet via MelonLoader.
