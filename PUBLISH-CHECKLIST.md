# Publish Checklist — `Ambermoon-Godot-Remake` (`v0.5.0` Beta)

Follow these steps from the project root to commit and publish **`v0.5.0` (Beta)** (Windows x64 + Linux `x86_64`) at `https://github.com/A5Projects/Ambermoon-Godot-Remake`.

> **Pre-flight status**: `README.md`, `RELEASE-NOTES.md`, `PUBLISH-CHECKLIST.md`, `Build.ps1`, `docs/screenshots/*.png` (all 11 PNGs), `Release/Ambermoon/`, `Release/Ambermoon-Linux/`, `Release/Ambermoon-Godot-Remake-v0.5.0-win64.zip`, `Release/Ambermoon-Godot-Remake-v0.5.0-linux-x86_64.tar.gz`, and `Release/SHA256SUMS.txt` are staged and ready. `git commit`, `git push`, and `gh release create` have intentionally NOT been run yet.

---

## 1. Review Working Tree (`git status`)

```powershell
git status
```

Verify in `git status`:
- **Excluded (NOT listed)**: `Windows/`, `Linux/`, `Release/`, `game/.godot/`, `game/bin/`, `game/obj/`, `Saves/`, `/screenshots/`, `__pycache__/`, `*.log`, `*.tmp`, `game/art/town/_gen_tmp/`, `game/art/world/_gen_tmp/`.
- **Included (listed)**: `README.md`, `RELEASE-NOTES.md`, `PUBLISH-CHECKLIST.md`, `Build.ps1`, `.gitignore`, `docs/screenshots/` (11 PNGs), updated `game/` source (including `export_presets.cfg`), locale, shaders, and Forest Moon / Dor Grestin HD assets.

## 2. Verify Zero Files Exceed GitHub’s 100 MB Hard Limit

```powershell
Get-ChildItem -Recurse -File |
  Where-Object { $_.FullName -notmatch '\\(\.git|Windows|Linux|Release|\.godot|bin|obj)\\' -and $_.Length -gt 50MB } |
  Sort-Object Length -Descending |
  ForEach-Object { "{0:N2} MB  {1}" -f ($_.Length / 1MB), $_.FullName }
```

Expected result:
- Only **`game\art\world\world.bin` (68.22 MB)** is above 50 MB (GitHub prints a harmless soft advisory for 50–100 MB files, well under the 100 MB push limit).
- **Zero** tracked files exceed 100 MB.

## 3. Verify Release Archive Integrity

```powershell
Get-Content Release\SHA256SUMS.txt
(Get-FileHash Release\Ambermoon-Godot-Remake-v0.5.0-win64.zip -Algorithm SHA256).Hash.ToLowerInvariant()
(Get-FileHash Release\Ambermoon-Godot-Remake-v0.5.0-linux-x86_64.tar.gz -Algorithm SHA256).Hash.ToLowerInvariant()
```

Confirm both SHA-256 hashes match `Release\SHA256SUMS.txt` and `RELEASE-NOTES.md` identically, and that `Windows\Saves\`, `Windows\screenshots\`, and prior archives in `Release\` remain untouched.

## 4. Commit & Push `v0.5.0` (Beta)

```powershell
git add -A
git commit -m "Release v0.5.0 (Beta)"
git push
```

## 5. Publish GitHub Pre-Release `v0.5.0`

```powershell
gh release create v0.5.0 `
  Release/Ambermoon-Godot-Remake-v0.5.0-win64.zip `
  Release/Ambermoon-Godot-Remake-v0.5.0-linux-x86_64.tar.gz `
  Release/SHA256SUMS.txt `
  --title "Ambermoon Godot Remake v0.5.0 (Beta)" `
  --notes-file RELEASE-NOTES.md `
  --prerelease
```

## 6. Post-Publish Sanity Checks

1. Open `https://github.com/A5Projects/Ambermoon-Godot-Remake` and confirm all 11 screenshots in `README.md` render cleanly and the Beta + Immersive Edition notices appear at the top.
2. Open `https://github.com/A5Projects/Ambermoon-Godot-Remake/releases/tag/v0.5.0` and confirm the Pre-release badge, `Ambermoon-Godot-Remake-v0.5.0-win64.zip`, `Ambermoon-Godot-Remake-v0.5.0-linux-x86_64.tar.gz`, and `SHA256SUMS.txt` are attached.
3. Optional: download the Windows zip and Linux `.tar.gz` to clean directories, verify SHA-256 hashes, extract, and confirm fresh startup (`Ambermoon.exe` on Windows, `./play.sh` on Linux).
