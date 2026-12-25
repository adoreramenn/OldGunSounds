# old gun sounds

makes guns from old mods go *bang* instead of *bangbangbangbangbangbangbangbang* when you click once. for SPT 5.0.

**DISCLAIMER: this is vibecoded slop.** it's also brand new and hasn't been confirmed in game yet. protect your ears.

## the problem
claude was porting Eco's Attachment Emporium to SPT 5.0 for me, everything was going fine until i fired one single shot out of the kochevnik and got half a mag of noise.

turns out old tushonka stored automatic fire as one long recording of 16 shots, and cut it off when you let go of the trigger. 5.0 wants a separate recording for every shot. so it takes that old recording and plays **the entire thing, for every bullet**. over 30 guns did this.

## the fix
- plays one shot out of the 16 per bullet, a different one each time
- plays the gun's own echo afterwards. it's still in the old files, the game just forgot about it
- leaves every other gun alone

you could also just swap in the stock sounds, but then the custom guns don't sound custom anymore.

## where's the eco port?
not here, and it's not going to be. the license on Eco's mod doesn't allow sharing modified versions, and even if it did, it's common courtesy to not go around reuploading someone else's work.

so this is only the sound fix. it's all my own code, and there are no sounds or files from Eco's mod in it. go support the original.

## install
1. extract the zip from releases into your SPT 5.0 folder.
2. there is no step 2.

it does nothing by itself, you need a mod with old guns in it. it should work on any mod with this problem, but Eco's is the only one i've got.

settings are in `BepInEx/config/com.ramen.oldgunsounds.cfg`. you can turn off the echo, or the whole thing.

## building it yourself
you need the .NET 10 SDK, and an SPT install that's been launched at least once.

`dotnet build -c Release -p:SPTPath=<your SPT folder>`

## license
[GPL-3.0](LICENSE), copyright (C) 2026 adoreramenn. do whatever, just keep it open.
