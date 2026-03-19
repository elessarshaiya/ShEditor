# ShEditor

**ShEditor** is a WPF-based desktop editor for **Shaiya SData** files.
It is designed to make binary SData inspection and editing more understandable, starting with items and expanding toward a broader, profile-based editor for many Shaiya datasets.

The current direction is:

- keep the tool **fast and practical** for daily data work,
- make the UI easier to understand than raw binary tools,
- support **multiple SData families** instead of only items,
- preserve a clean workflow for **CSV export/import** and **SData save**.

---

## Current goals

ShEditor is being shaped into a general-purpose editor for common Shaiya datasets such as:

- items
- skills
- monsters
- NPCs
- NPC skills
- set items
- composite datasets such as NPC quest / shop related data

The long-term goal is not only to open these files, but to make them **readable**, **filterable**, and eventually **relationship-aware**.

---

## What has already been improved

Compared to the earlier item-only tool direction, the project has already been expanded in several important ways:

### UI and product identity

- Renamed from an item-specific studio direction to **ShEditor**
- English-only UI direction for better sharing and collaboration
- Added an **About** entry
- Reworked the main window toward a cleaner **workspace / records / inspector** layout

### Generic dataset loading

- Added a **profile-based dataset registry**
- Added fallback logic for datasets without a dedicated profile
- Added support for multiple common SData families instead of only `DBItemData`

### Item workflow

- Kept item-specific icon preview support
- Added icon picker support
- Fixed item icon mapping so stored icon values map more correctly to atlas cells
- Added item grouping direction for practical browsing

### CSV round-trip workflow

- Export data records to CSV
- Import data records from CSV
- Export text records to CSV
- Import text records from CSV
- Save modified data/text back to SData

### Composite / non-flat dataset direction

- Added early support for more complex datasets such as `npcquest`
- Added section-based filtering where a dataset is not a simple flat record list
- Started separating generic handling from dataset-specific handling

---

## Supported dataset profiles

The current profile registry includes dedicated handling for:

- `DBItemData`
- `DBSkillData`
- `DBMonsterData`
- `DBNpcData`
- `DBNpcSkillData`
- `DBSetItemData`
- `npcquest`

Any other dataset may still open through the generic fallback profile, depending on how cleanly it can be reflected from `Parsec.dll`.

---

## Main features

### 1. Workspace selection

- Select a Shaiya `Data` folder
- Detect available SData files
- Choose a primary dataset
- Load data only or load data + matching text pair

### 2. Record browsing

- Search records
- Filter by section/group depending on dataset type
- Browse records in a grid
- Keep item browsing closer to real working needs

### 3. Inspector view

- Overview summary
- Data fields
- Text fields
- Raw dump
- Icon preview for supported item datasets

### 4. CSV workflow

- Export data CSV
- Import data CSV
- Export text CSV
- Import text CSV
- Save back into SData

### 5. Item icon tooling

- Detect icon atlas/profile
- Preview icons
- Pick icon values through the picker window
- Refresh icon preview after changes

---

## Project structure

```text
ShEditor/
├─ Assets/
├─ Models/
├─ Profiles/
├─ Services/
├─ App.xaml
├─ MainWindow.xaml
├─ IconPickerWindow.xaml
├─ Parsec.dll
├─ ShEditor.csproj
└─ ShEditor.sln
```

### Important folders

#### `Models/`
Contains the working document and record models used by the UI.

#### `Profiles/`
Contains dataset-specific profile definitions and registry logic.
This is the base for scaling ShEditor beyond items.

#### `Services/`
Contains the core logic for:

- SData loading
- workspace discovery
- CSV import/export
- DDS decoding
- item icon resolution

---

## Tech stack

- **.NET 8.0**
- **WPF**
- **C#**
- external runtime dependency: **Parsec.dll**

This is currently a **Windows-only** desktop project because it uses WPF.

---

## Build instructions

### Requirements

- Windows
- **Visual Studio 2022** with .NET desktop workload
- **.NET 8 SDK**

### Open and build

1. Open `ShEditor.sln`
2. Restore packages if Visual Studio asks
3. Build the solution in **Debug** or **Release**
4. Make sure `Parsec.dll` is copied next to the output executable

### Expected output

The app is a desktop executable built from:

- `TargetFramework`: `net8.0-windows`
- `UseWPF`: `true`

---

## How to use

### Open a dataset

1. Launch **ShEditor**
2. Click **Data Folder**
3. Select your Shaiya `Data` folder
4. Choose a dataset from the dataset list
5. Click **Load Pair** to load data + text, or **Load Only** for data only

### Export and edit CSV

1. Load a dataset
2. Click **Export Data CSV** or **Export Text CSV**
3. Edit the exported CSV carefully
4. Re-import the CSV
5. Save changes back with **Save Data SData** or **Save Text SData**

### Edit item icons

1. Load `DBItemData`
2. Select an item record
3. Use the icon preview block in the inspector
4. Click **Pick** to choose an icon
5. Save the updated data SData when finished

---

## Current limitations

ShEditor is already useful, but it is still evolving. Some known limitations are expected at this stage:

- Some datasets are still handled by a **generic fallback viewer** instead of a dedicated viewer
- Composite datasets such as `npcquest` still need a more relational UI
- Item grouping still needs to become a first-class category tree rather than a simple dropdown
- Some datasets may require better automatic text-pair matching
- Save/import validation can be made stricter
- Unknown fields are not yet annotated semantically

---

## Recommended next improvements

The next major upgrades that would make ShEditor much stronger are listed below.

### 1. Dataset-specific viewers

Build dedicated viewers for complex files instead of forcing everything into a flat grid.

High-value candidates:

- `npcquest`
- quest-related datasets
- shop/merchant datasets
- skill effect datasets

### 2. Better item browser

Replace the current item filter with a more deliberate category browser such as:

- All items
- Weapons
- Light Gears
- Fury Gears
- Accessories
- Lapis
- Capes
- Mounts
- Consumables
- Pets
- Wings
- Costumes

And eventually make it a **tree view** instead of only a dropdown.

### 3. Relationship-aware inspector

For complex datasets, selecting one record should show linked child data.

Examples:

- merchant → merchant items
- NPC → linked quests
- quest → related translation rows
- item → related icon/profile context

### 4. Safer editing workflow

- dirty state tracking
- save prompts
- undo/redo
- change preview before save
- validation before CSV import is committed

### 5. Better unknown-field research workflow

- highlight fields with likely gameplay importance
- allow field notes/comments
- allow profile tuning without recompiling the whole app

### 6. More data coverage

Future candidate datasets:

- quest data
- skill text/effect families
- mob skill families
- animation/effect-related binary tables
- map-linked data
- pet/mount/costume-specific tables

---

## Ideas that can be added later

Some good expansion ideas for ShEditor:

- field-level diff view between two SData files
- side-by-side compare mode
- bulk search/replace tools
- episode-aware presets
- import/export profiles for different emulator/client variants
- better icon atlas browser
- image cache for faster icon navigation
- semantic field tooltips
- plugin system for new dataset profiles
- quick documentation panel inside the app

---

## Development philosophy

ShEditor should aim to be:

- **practical** for real Shaiya work,
- **understandable** for dataset exploration,
- **extensible** for future SData families,
- **clean enough** to grow without turning into another one-off tool.

The main idea is simple:

> Start from a useful editor for real data work, then grow it into a broader Shaiya SData exploration platform.

---

## Notes for contributors / future work

When extending the project:

- prefer **profile-based behavior** over hardcoding UI logic everywhere
- keep item-specific logic isolated where possible
- preserve original record ordering when browsing data
- do not force every dataset into the same visual model if the source data is composite
- favor readable UI over overloaded tool windows

---

## Version

Current project version in the provided project file:

- **2.0.0**

---

## License / internal use note

No explicit open-source license has been added yet.
If the project is meant to be shared publicly, add a proper license file and clarify redistribution rules for bundled dependencies such as `Parsec.dll`.
