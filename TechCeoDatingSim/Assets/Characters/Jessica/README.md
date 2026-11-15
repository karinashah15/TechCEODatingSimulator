# Jessica Brown (character 2) - innocent date

Jessica is **not a spy** (right call: "she's innocent", second date). Everything suspicious about her has an innocent reason.
All her text lives in one file: `Resources/Characters/Jessica/jessica_dialogue.json`. Edit that, then rebuild.

## Build and play her date
1. Menu **Tech CEO Dating Sim > Jessica > Build Jessica (files + date scene)**. It makes, in `Generated/`:
   `Jessica - First Date` (Conversation Script), `Jessica - Phone` (Phone Contents), `Purse Props/` (gun, tampon,
   US licences) and **`Jessica Date.unity`**: a copy of `FirstSceneRestarurant` with her conversation, phone,
   purse, the **woman 4** model and the "she's innocent" CIA ending. The team's restaurant scene and scripts are not changed.
2. It also points the title screen's **SECOND DATE** button at `Jessica Date` and adds that scene to the game's scene
   list (the only team files it touches: `TitleScene.unity` and Build Settings). The old `SecondDate` scene is left as is.
3. Play from the title screen, or open her scene (menu **Open Jessica's date scene**) and press Play. Rebuild after
   editing the JSON or after the team changes the restaurant scene (her scene is regenerated from theirs each time).

## Her story (each suspicious thing, and what explains it)
| Looks suspicious | Innocent reason | Where the player finds it |
|---|---|---|
| Note in Japanese | Letter from her grandmother in Kyoto; mum's family is Japanese | Phone: Obaachan thread |
| Photo, "Kyoto, Japan" | Obaachan's house, childhood summers | Phone: Obaachan thread + photo |
| British pounds | Pocket money from her British granddad, London work trip | Phone: Dad thread, flight email |
| California licence, but grew up in Tokyo | Moved to Silicon Valley for work | Dialogue: objective 3 opening |
| Gun | Legal: carry licence under 4 tampons | Purse + Priya "range day" thread, sheriff email |
| "The package is ready. Don't tell her!" | Coworker's surprise birthday cake | Phone: bakery email |

## What's in this folder
- `Scripts/` (assembly `TechCeoDatingSim.Jessica`): data classes, loader + validation, `JessicaConversation`
  (plain C# conversation logic, not needed by the team's ChatBoard), `JessicaEvidence`, and a no-UI debug runner.
- `Props/JessicaPurseProp.cs`: builds the gun / tampon / licences in code, like the team's `PurseItems`.
- `Editor/JessicaBuilder.cs`: the build menu. It also checks the result and lists any problem in the Console.
- `Tests/`: EditMode tests (Window > General > Test Runner > EditMode > Run All). JSON check without Unity:
  `python tools/validate_jessica.py` from the project folder.

## Assumptions (please review)
- **Objective 1 is a DRAFT**: the design doc's version wasn't available. It reuses the earlier lines, with "Birmingham"
  changed to "Tokyo". Objectives 2-6 are the design doc's lines; only words the PDF copy had glued together were split.
- **Family is PROPOSED**: British dad (surname Brown), Japanese mum (she grew up in Tokyo), Obaachan (grandma) in Kyoto.
- **Purse and phone are PROPOSED**: the design doc's list plus the gun, 4 tampons and carry licence.
- Anger: GOOD -1, NEUTRAL 0, BAD +2, `angerPerPoint` 0.17, so about 3 bad answers fill the bar (placeholder).
- Age 27 (born 8 March 1999, as of November 2026).
- Her own (new) text in the JSON's `game` section: exit line, break and hit reactions, purse/phone-caught lines,
  her order with the waiter, goodbye, and both newspapers (bad date, and the CIA verdict) with captions.
- Her phone has the team's newer sections too: home-screen notifications, Instagram (cousin Yuki writes Japanese in English letters), calendar, contacts and notes. Her photos are drawn with the team's PhonePictures shapes
  (her `picture` scripts), saved to `Generated/Phone Pictures/`; "Mum and Dad" reuses the team's `parents` drawing.
- **Two small team-code changes** (Emily's date is unchanged): `GameOverScreen` gained a `SecondDate` photo and an
  optional caption; `DateEnding` picks the photo from what really happened (an innocent date is not shown escaping
  on a plane) and has optional `Win/Lose Caption` fields. Before this, every caption named "Emily Smith".
- She uses **woman 4**; the restaurant's other diners are women 2, 3, 5 and Emily is woman 1.
- The phone font only has plain English letters, so phone and chat text must avoid accents and curly quotes.
  Her grandmother's Japanese note is written in English letters (romaji): the fonts have no Japanese characters.

## JSON schema (reuse for other characters)
- Top level: `characterId`, `characterNumber`, `displayName`, `isSpy`, `profile`, `objectives[]`, `evidence`, `game`.
- `objectives[]`: `id`, `title`, `opening` (Line), `options[]` of `{ id A-D, outcome GOOD|NEUTRAL|BAD, angerDelta, question, answer }`.
  Line: `{ lineId, speaker "Jessica"|"Guy", text }`.
- `evidence.purse.items[]` (top of the purse first): `id`, `label`, `kind` (team: DriversLicense, Money, Note, Gum, Lipstick,
  HairTie, Photo; Jessica: Gun, Tampon, DriversLicenseUS, CarryLicense), `text`, `depth`, `verdict` normal|suspicious|clears,
  optional `clearedBy` / `clears` (purse links), `explainedBy[]` (phone ids or lineIds), `license{fullName,dateOfBirth,hometown,issuingRegion}`.
- `evidence.phone`: `owner`, `threads[] {id, contact, time, messages[{fromHer, text}]}`, `emails[] {id, from, subject, time, body}`,
  `photos[] {id, caption, colour "#RRGGBB"}`; each also has `category`, `redHerring`, optional `innocentExplanation` (team only).
- `game`: `model`, `angerPerPoint`, `exitLine`, `breakReactions[]`, `ending {briefing, win/lose headline + subheadline}`.
