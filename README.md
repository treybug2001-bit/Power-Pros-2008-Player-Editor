# Power Pros 2008 Player Editor

Edits Success, password and MLB Life players of MLB Power Pros 2008 (Wii, RL8E54) for the PC recompilation, and makes rosters of real MLB seasons.
It works with your own copy of the game. No game files, saves or player pictures are included here.

## Getting started

Needs 64-bit Windows 11, or Windows 10 from version 1809 on (only tried on Windows 11). Nothing has to be installed.

1. Download `PowerPros2008PlayerEditor.zip` from the [latest release](https://github.com/treybug2001-bit/Power-Pros-2008-Player-Editor/releases/latest) and unpack it.
2. Start `Player Editor.exe` and leave it next to the `data` folder. The program is not signed, so Windows may show a warning the first time.
3. It finds the game's save by itself; "Open save..." picks another one.

## Passwords

1. In the game, copy a password (My Data > View or Delete Custom Players > Password Display > COPY, or Ctrl+C).
2. In the editor press "Paste" (Ctrl+V), or "Import .txt" for a file the game exported.
3. Change what you like. The new password at the bottom follows every change.
4. Press "Copy password" and paste it in the game under My Data > Password Input (PASTE, or Ctrl+V).

The game's password screen takes 156 characters. The editor shows the length and refuses to copy a longer one.

## Players in the save

- The list shows every finished Success or password player. Edit, delete, or add one with "Add to save", then press "Save to game".
- Close the game first; the editor refuses to save while it runs.
- Every save makes a backup first, in `UserData\PlayerEditorBackups`. To go back, copy a backup over `pm3usma.dat`.
- A Success game saved part-way also appears, with its experience points, vitality, condition and money.
- A player already on an Arrange team is a separate copy there and keeps the old stats.
- Roster mods use their own saves; pick them in the box at the top.

## MLB Life careers

Your careers (`pm3usmy0.dat` to `pm3usmy2.dat`, next to the main save) are at the top of the list under "My players". Everything about the player can be
edited; the "MLB Life" tab has money, salary, fans, vitality and fatigue. "Copy to my players" makes a normal player out of a career.
Each career file gets its own backup when you save.

The field for fans was worked out from the saves, not from the game's code. Changing the main position of a running career is untried.

## Modern rosters

1. Press "Modern rosters", pick a season (2015 to now) and press "Get rosters". The first time takes a minute or two; needs internet.
2. Look through the teams and change what you like. The line under the name shows the season behind the ratings.
3. "Save as roster mod..." writes a new folder in the game's `mods` folder. Switch it on in the launcher under MODS and other roster mods off.
   Saved rosters can be opened again from the season box.

"Add to save" and "Add team to my save" put players next to your own instead, without a mod.

- The newest season uses today's 40-man rosters and adds free agents who played regularly. Older seasons use the rosters of September 20.
- A roster mod has its own saves in the game. Careers and seasons already started keep the players they have.
- Once you change a player of the league inside the game, that save keeps its own copy of the whole roster and the game uses it instead of the mod's file. Later
  changes to the mod do not show in that save; the editor does not update the copy.

### Check eyes

"Check eyes" shows each player's eyes from the portrait next to the eyes in the game, least certain players first. Click the pair that fits better, set light or
brown, or press "Looks right, next" (Enter; Page Down skips, Page Up goes back). Whatever you settle is remembered in `eye-picks.txt` next to the program and used
in every roster you make from then on, for any season. "Find" goes straight to a player.

For a roster saved earlier, open it, press "Check eyes" and then "Fill in from portraits": everyone who still has the plain round eyes gets the ones read from the
portrait, and nothing else changes. Then save it as a mod again.

The pictures of the eyes come from your installed game. If they are not found, the page shows only the names.

How it decides:

- **Ratings** come from the last three seasons, the newest counting most, on the scale the game's makers used for 2007: the formulas were fitted to how they
  rated that year's players. Sprint speed, arm strength, range, framing, pitch speed and pitch quality come from Statcast. Players with little time in the majors
  are rated from AAA and AA, marked down.
- **Special abilities** go to the players who lead in the number behind them, to about as many as in the original roster. Some have no number behind them
  (sliding head first, rain, morale ...) and are left off.
- **Looks** are read from a portrait: skin tone, eye color, facial hair and its color, and hair as far as a cap shows it. Skin is read mostly from the neck, which the
  face shades from sun and flash, and the steps between tones follow the ones the game's makers gave their own players. Eye color is judged against the skin around it.
  The portrait decides, never race, name or country: no database lists race, and it would not tell a tone or an eye color anyway. Long beards and hard light
  still fool it now and then, mostly by one step. Eyewear and gear are not read. The second skin tone is never given, because nothing in a photo tells
  it from the first; pick it by hand under "Looks". Players who are on no team page are looked up by name and birthday; those without a portrait look plain.
- **Eye shape** is measured, too: how much the eyes slant, whether a fold shows over the lid and how wide they open, allowing for a smile and a tilted head. It is the
  least certain part. Two different photos of the same player gave the same shape for 50 of 102 players (chance: 16), and side by side with a random other shape the
  chosen one looked closer in 60 of 93 cases, so go over the players you care about with "Check eyes". Intense, Pencil Thin, Dot and Thin eyes are never given by
  the program, only by you.
- **Teams**: 25 in the majors, pitching roles, both batting orders and the All-Star teams are chosen by the ratings, not taken from real line-ups.

Sources: MLB's stats service (statsapi.mlb.com), Baseball Savant, and portraits from ESPN (MLB's own for players who have left). Their data is for personal,
non-commercial use, so do not publish the downloads. Copies are kept in `%TEMP%\PowerProsRosters` (small pictures of the face and eyes only) and can be deleted at any time.

## Good to know

- The announcer's name is stored only in the save, not in passwords.
- Red numbers under "Advanced" are fields whose meaning is unknown.
- Season mode saves are not covered.

## Building and testing

`build.cmd` makes `Player Editor.exe` with the C# compiler that comes with Windows. The source is C# 5 and WPF, without other libraries. `Player Editor.exe --test` holds the checks (`src\Tests.cs`, `src\WindowTest.cs`); they work on copies of your own saves, which are
not included.

## Credits and license

The editor is under the [GNU General Public License, version 3](LICENSE).

The eyelids are traced by two small models in `data\models` that Windows runs itself; no picture leaves the PC. They are Google's MediaPipe face mesh and iris models
(Apache License 2.0, `data\models\LICENSE.txt`), as converted by [QtMeshEditor](https://huggingface.co/fernandotonon/QtMeshEditor-facemesh-onnx) and
[IrisBarracuda](https://github.com/keijiro/IrisBarracuda). Without that folder everything else works and everyone gets round eyes.

Field names, pitch and appearance names come from [PowerUp](https://github.com/CSho27/PowerUp). `data\names.csv` was made from the lists
shipped with the recompilation (PowerUp and PowerUp+, GPLv3).

This is an unofficial fan project. It is not connected with Konami, Major League Baseball, the MLB Players Association or ESPN, and their names belong to them.
