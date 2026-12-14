# PracticeSkipCourse

A PlateUp! mod that lets you fast-forward your customers in practice mode. No more waiting
through starters and mains when what you want to practice is dessert.

## How to use it

Start practice mode, wait for customers to sit down, then use one button:

| What you want | Keyboard | Controller |
| --- | --- | --- |
| Skip to the **next meal** | Tap **period** (`.`) | Tap **L3** |
| Skip the **whole course** | Hold **period** for half a second | Hold **L3** for half a second |

**L3** means pressing the left stick in until it clicks.

- A **tap** happens when you let go.
- A **hold** happens while the button is still down. It skips one course each time, so let go
  and hold again to skip another.

## Meal or course?

On most restaurants each course is a single meal, so a tap and a hold do nearly the same thing.

On **Upton Abbey**:

- **Tap** moves the guests from the first meal to the second.
- **Hold** skips all meals in this course and goes to the next.

## What to expect

- A skip applies to **every seated group** at once.
- Your customers are ready to order again straight away.
- If they haven't ordered yet, you skip the meal they were about to order.
- Food already served turns into dirty plates, as if it had been eaten.
- When there is nothing left on your menu for a group, they leave.
- As in normal play, your cards may let a group repeat a course. A tap can trigger this; a
  hold always moves on.
- Groups still queueing or walking to their table aren't affected.
- Nothing happens outside practice mode or while the game is paused.

**Playing online:** only the host needs the mod, and only the host's controls work. Everyone
playing on the host's machine can use it.

## Installing

### Steam Workshop
Click subscribe on the workshop page https://steamcommunity.com/sharedfiles/filedetails/?id=3855965225

### Local Install

Download `PracticeSkipCourse-<version>.dll` from the latest entry on the
[Releases page](https://github.com/KahunaDevs/PracticeSkipCourse/releases). That one file is all
you need.

1. In Steam, right-click **PlateUp!**, then choose **Manage > Browse local files**.
2. Open the folder that contains `PlateUp.exe`.
3. Open the `Mods` folder, creating it if it isn't there.
4. Inside it, make a folder called `PracticeSkipCourse`.
5. Copy the downloaded `.dll` into that folder.
6. Restart the game.

To **update**, delete the old `.dll`, copy in the new one and restart the game. Keep only one
version in the folder.
To **remove** the mod, delete the `PracticeSkipCourse` folder.

## Something not working?

- Check that you're in practice mode and that the group is sitting at a table.
- Restart the game after installing or updating.
- Press `Windows + R`, paste `%USERPROFILE%\AppData\LocalLow\It's Happening\PlateUp` and press
  Enter. Open `Player.log` and search for `PracticeSkipCourse`. There is a line when the mod
  loads and one for every skip. No lines at all means the mod didn't load, so check the
  install steps.

## Building it yourself

Only needed if you want to change the mod. You need the .NET SDK (8 or newer) and PlateUp!
installed. Harmony and KitchenLib aren't required.

```
dotnet build -c Release
```

This also installs the mod into your game. If the game is not in the default Steam folder:

```
dotnet build -c Release -p:PlateUpGameDir="D:\SteamLibrary\steamapps\common\PlateUp\PlateUp"
```

## AI disclosure

This mod was made with the help of AI. The project was created using Claude Code, with the author directing the work. All code has been reviewed, approved and tested by the author. The thumbnail image was generated at the authors direction with GitHub Copilot using GPT Image 2.5 Flare.
