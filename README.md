# VR симулятор растениеводства на Unity

Учебный VR-проект на **Unity 6 (6000.6.8f1)**: игрок в шлеме сажает семена, поливает грядки
и собирает урожай.

## Что уже настроено

| Компонент | Значение |
|---|---|
| Product Name | `VR симулятор растениеводства на Unity` |
| Цветовое пространство | Linear |
| Active Input Handling | Input System (new) |
| XR Plugin Management | подключён, загрузчики **OpenXR** + **Oculus** (Standalone и Android) |
| OpenXR | профиль контроллеров **Oculus Touch**, режим рендера **Single Pass Instanced** |
| XR Interaction Toolkit | 3.7.0 + встроенные сэмплы **Starter Assets** и **XR Device Simulator** |
| Сцена | `Assets/Scenes/GardeningSimulator.unity` (добавлена в Build Settings) |

Пакеты (см. `Packages/manifest.json`): `com.unity.xr.interaction.toolkit`,
`com.unity.xr.openxr`, `com.unity.xr.oculus`, `com.unity.xr.management`,
`com.unity.inputsystem`.

## Как играть

1. Откройте проект в Unity Hub (Unity 6).
2. Откройте сцену `Assets/Scenes/GardeningSimulator.unity`.
3. **Без шлема:** меню `XR Interaction Toolkit` → включите **XR Device Simulator**
   (`Window > XR > XR Device Simulator` / сэмпл уже импортирован в `Assets/Samples`),
   нажмите Play. Мышь — обзор, WASD — движение, G — захват.
4. **В шлеме:** подключите Quest/PCVR, `File > Build Settings > Android` (для Quest)
   или `Windows` (для PCVR), Build and Run.

### Игровой цикл

- На столе лежат пакетики семян и лейка — берите их рукой (триггер/грип).
- Поднесите пакетик к грядке → семя сажается в свободный слот.
- Полейте грядку лейкой (носик с «потоком воды» должен касаться грядки) — почва темнеет.
- Растение растёт ~18–30 секунд (только пока влажное), проходит стадии
  «семя → росток → рост → спелость».
- Спелое растение можно сорвать рукой — счётчик «Урожай» на щите увеличивается.

## Скрипты (`Assets/Scripts`)

- `Plant.cs` — стадии роста, полив, визуал, сбор урожая.
- `PlantBed.cs` — приём семян и воды, слоты, цвет почвы.
- `SeedPacket.cs` — пакетик семян (какая культура и скорость роста).
- `WaterStream.cs` — маркер «потока воды» у лейки.
- `GardenManager.cs` — счётчик урожая.
- `Assets/Editor/GardeningVRSetup.cs` — меню `VR Симулятор` для повторной автонастройки
  (XR + импорт сэмплов + пересборка сцены).

## Если что-то нужно перенастроить

Меню **VR Симулятор → 1. Настроить проект целиком** — заново создаст XR-настройки и сцену.
Меню **Project Settings → XR Plug-in Management** — проверить галочки OpenXR/Oculus.
