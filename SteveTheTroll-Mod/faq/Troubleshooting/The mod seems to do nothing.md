The mod seems to do nothing, what do I check?

Check that `[General] Enable Mod` is true in `BepInEx/config/com.kydldev.SteveTheTroll.cfg` and that KydlCore is installed. The slippers only show up in the crafting list after you pick up one of their materials, and tamed trolls only work while you wear the slippers. If a part (slippers, costume, trolls, hubs, riding) was switched off when the game started, switching it on later needs a game restart. Turn on `[DebugLog] Enable`, reproduce the problem and read `BepInEx/LogOutput.log`.
