# Publish Checklist — `Ambermoon-Godot-Remake` (`v0.4.0` Beta)

Follow these steps from the project root to commit and publish **`v0.4.0` (Beta)** at `https://github.com/A5Projects/Ambermoon-Godot-Remake`.

> **Pre-flight status**: `README.md`, `RELEASE-NOTES.md`, `Build.ps1`, `docs/screenshots/*.png` (all 11 PNGs), `Release/Ambermoon/`, `Release/Ambermoon-Godot-Remake-v0.4.0-win64.zip`, and `Release/SHA256SUMS.txt` are staged and ready. `git commit`, `git push`, and `gh release create` have intentionally NOT been run yet.

---

## 1. Review Working Tree (`git status`)

```powershell
git status
```

Verify in `git status`:
- **Excluded (NOT listed)**: `Windows/`, `Release/`, `game/.godot/`, `game/bin/`, `game/obj/`, `Saves/`, `/screenshots/`, `__pycache__/`, `*.log`, `*.tmp`, `game/art/town/_gen_tmp/`, `game/art/world/_gen_tmp/`.
- **Included (listed)**: `README.md`, `RELEASE-NOTES.md`, `PUBLISH-CHECKLIST.md`, `Build.ps1`, `docs/screenshots/` (11 PNGs), updated `game/` source, locale, `fx.bin`, `worldmap.bin`, and HD assets.

## 2. Verify Zero Files Exceed GitHub’s 100 MB Hard Limit

```powershell
Get-ChildItem -Recurse -File |
  Where-Object { $_.FullName -notmatch '\\(\.git|Windows|Release|\.godot|bin|obj)\\' -and $_.Length -gt 50MB } |
  Sort-Object Length -Descending |
  ForEach-Object { "{0:N2} MB  {1}" -f ($_.Length / 1MB), $_.FullName }
```

Expected result:
- Only **`game\art\world\world.bin` (68.22 MB)** is above 50 MB (GitHub prints a harmless soft advisory for 50–100 MB files, well under the 100 MB push limit).
- **Zero** tracked files exceed 100 MB.

## 3. Verify Release Archive Integrity

```powershell
Get-Content Release\SHA256SUMS.txt
(Get-FileHash Release\Ambermoon-Godot-Remake-v0.4.0-win64.zip -Algorithm SHA256).Hash.ToLowerInvariant()
```

Confirm both hashes match identically (and match `RELEASE-NOTES.md`), and that `Windows\Saves\` and `Windows\screenshots\` remain untouched.

## 4. Commit & Push `v0.4.0` (Beta)

```powershell
git add -A
git commit -m "Release v0.4.0 (Beta)"
git push
```

## 5. Publish GitHub Pre-Release `v0.4.0`

```powershell
gh release create v0.4.0 `
  Release/Ambermoon-Godot-Remake-v0.4.0-win64.zip `
  Release/SHA256SUMS.txt `
  --title "Ambermoon Godot Remake v0.4.0 (Beta)" `
  --notes-file RELEASE-NOTES.md `
  --prerelease
```

## 6. Post-Publish Sanity Checks

1. Open `https://github.com/A5Projects/Ambermoon-Godot-Remake` and confirm all 11 screenshots in `README.md` render cleanly and the Beta + Immersive Edition notices appear at the top.
2. Open `https://github.com/A5Projects/Ambermoon-Godot-Remake/releases/tag/v0.4.0` and confirm the Pre-release badge, `Ambermoon-Godot-Remake-v0.4.0-win64.zip`, and `SHA256SUMS.txt` are attached.
3. Optional: download the zip to a clean folder, verify its SHA-256 hash, extract, and double-click `Ambermoon.exe` to confirm fresh-machine startup.
