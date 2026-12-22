# Working on the NYP Open House Cloud Game

Unity **6000.3.13f1**, URP 2D, WebGL.

## Branches
- Work on your own branch and open a pull request. Don't push straight to `main`, `Game_First_Draft` or someone else's branch.
- `wei-li` is Weili's. `denni-algorithm-chef` has the full game with every change so far.

## Don't break these
- **Weili's map is the base.** Never run `Build Map Gameplay` or `Build Trophy Hall` on it: they wipe hand edits. Use `Apply Denni fixes (keep hand edits)`.
- **Quest ids never change** (`Wire Game`, `Download/Upload Game`, `LLM Game`, `Harness Game`). Saves and the Firestore rules use them. Change what players see in `QuestManager.Shown()`.
- **UI uses the pixel style**: sprites in `Assets/Resources/PixelSkin`, PixelifySans for titles and buttons, OHFont for body text.
- **NPCs match the player's size**: PPU 20.222223, pivot (0.5, 0.5).
- **No passwords or keys in files.**

## Before you push
1. Unity compiles with 0 errors.
2. `Tools > Open House > Run Story Test` passes with 0 failed (result in `StoryTest.status`).
3. Look at each screen you changed, on PC and phone size. In a browser, add `?mobile=1` to the link.

## Putting a build live
```powershell
.\deployment\deploy-web.ps1 -Build    # story test, build, version bump, push, live check
.\deployment\deploy-web.ps1 -DryRun   # only check
```
It pushes to the personal site repo only.
