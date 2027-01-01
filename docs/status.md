# Status

Last updated 2026-12-31

**Current work:** the **Haiba prototype** (branch `haiba-prototype`), approved by the user on 2026-12-22: a short five-a-side rooftop match with one shared "haiba" meter. The 11-a-side game (M0 to M5, closed and tagged) stays as it is and becomes the "classic mode" later. M6 Career is on hold.

## Haiba prototype (2026-12-22)
- Playable: `game/Builds/Haiba/Haiba.exe`. Simulation in `packages/com.hadaf.simulation/Runtime/Street`, the rest in `game/Assets/Hadaf/Street`, build with `bash tools/dev/unity.sh Hadaf.EditorTools.StreetBuild.Build`.
- In it: walls instead of outs, wall passes, dodge against tackle, first-time play, the meter and its ten lit seconds (goals count double for either side), three levels, kicks, tackles and dives timed from the simulation's ticks, Arabic and English.
- Checks: `tools/dev/suite.sh` (whole .NET suite), `street.sh`, `human.sh` (how a scripted ordinary person fares at each level), `haiba-shots.sh` (pictures and frame times).
- **Part 3, after the user played it** (same moves again and again, slow keeper, ball spinning in his hands, rival shoving a standing carrier, no contact between ball and bodies):
  - The ball meets bodies (`StreetBodies.cs`): it comes off legs and chests, about 29 blocks a match. Players keep apart; the man on the ball gives only 12% of a push. The defender stands off, puts a foot in or slides, and turns away with the ball.
  - Keeper: quicker dive timed to the ball's arrival, standing reflex saves, parries off palm or fingertips. The ball sits still in his hands until he rolls or throws it, and rivals leave him room.
  - 65 action clips (some are mirrored copies, all from the Mixamo pack already in the licence log), chosen per situation and alternated left and right (`StreetPoses.cs`); arms reach for the ball.
  - `-film` with `-shots` writes strips of 15 frames around each event, to judge movement by eye.
- **Part 4, after the user asked for it** (bodies in each other near goal, the shooter's leg, how players run, a better player model):
  - Our own players: one body on one skeleton, ten heads and heads of hair, ten painted looks, sculpted from formulas in Blender (`tools/blender/street_player.py`, about 5 minutes; `draft 1 6` builds two men in under a minute). 9,000 triangles for the body, 2,600 the head, up to 2,400 the hair (about 56,000 before). One material each. Only the rooftop match uses them.
  - Bodies keep further apart and men off the ball steer round each other (`StreetBodies.Steer`): three within a metre 2.0% of the time (5.7% before), near a goal 0.1%, changes of acceleration down 30%. Limits are now in `Players_do_not_stand_in_each_other_and_run_smoothly`.
  - The kicking leg comes down about 0.24 s after the hit. Legs follow the way a man goes while his chest stays where he faces, speeds are eased, heads follow the ball, slides stay on the floor (`CharacterAnimator.Fluid`, off in the classic match).
  - Levels tuned again, because better spacing meant fewer goals: keeper reach 0.82 m, normal and hard sides a little slower and less exact.
- **Part 5, after the user asked for it** (shorter match, faster and better play, stance, own buttons, the USB pad, something to dazzle):
  - Match of 3:00 (or 2:00 from the menu), golden goal 0:45. Faster running, passing, shooting and restarts; shorter stuns and cooldowns.
  - New play: the lob (over a leg or to a man running in), the sweet strike (let go in the green part of the bar), volleys, a pass-and-run. The AI passes to the better-placed man, runs in behind, covers the shot line and swaps who presses. `A_side_that_thinks_beats_one_that_does_not`: 472 goals to 281 in 160 matches.
  - Stance: straighter back, higher hips, knees and feet apart, weight shifting (`CharacterAnimator.Posture`, off in the classic match). Running: back lean 28 to 16 degrees, hips 0.87 to 0.90 m. Measured by `Hadaf.EditorTools.StreetStance.Sheet`.
  - Controls (`StreetControls.cs`): every key and pad button can be changed on a page, two actions swap when they clash, a stick wired sideways can be taught its up and right; kept per make of pad. `-padtest FILE` sends real input events from a made-up USB pad through menus, play and that page: 26 of 26 checks.
  - Menus (title, pause, result with figures, buttons), goal replays from three cameras, sunset, night or midday, confetti, a net that moves, softer cloth folds. `-ui DIR` takes pictures of every page.
- **Part 6, better player models** (the user tried AI 3D generators, then asked us to make the model ourselves):
  - Heads sculpted again to proportions measured on a reference picture the user made: jaw, lids, brows, lips, ears, nape, faded sides, finer curls. Number 7 of our side follows that picture. Nothing from the picture or from the two generated `.glb` files is in the game.
  - Shirt: the web under the raised arm is gone (weights by nearest part, `armhole`), calmer folds, stitches, a clean diagonal band. Rounder shoes. Colour sheets are 2048 (were 1024), body 11,000 triangles (was 9,000).
  - Player files are LFS-lockable: `git lfs lock` before a rebuild, unlock after the push. A full build takes about 6.5 minutes.
  - Demo match at 1600x900 in a window: 56.9 fps mean, 99% of frames within 17.5 ms. Game size 324 MB (was 284).
- **Part 7, after the user asked for it** (arms, celebrations, faster and cleaner play, anything that looks bad):
  - Arms: they swing with the opposite leg and open for balance in turns and duels (`Animation/BodyPose.cs`, off in the classic match); hands are loosely closed, not flat.
  - Celebrations (`StreetParty.cs`): knee slide, folded arms, leap with a turn, somersault, dance, hand to the ear; mates run in and jump, clap or pump their fists; the beaten hold their heads or hips. The simulation picks them (`StreetMatch.Party`), a press skips them after 0.75 s, and the winners gather at full time. `Hadaf.EditorTools.StreetStance.Party` draws them all on one sheet.
  - Play: faster running, passing, shooting, tackles, dives, keeper's throws and restarts. Levels tuned again for it.
  - Picture: crisp court lines and little wear, the goal text below the players, men standing before the camera hidden in replays and celebrations, faster replays. Shadows 48 m, 2 cascades; the court picture stays 2048.
  - `report.txt` of a `-shots` run now gives the opening time apart from the frame times, and lists frames over 50 ms.
- **Part 8, after the user played part 7 and said the speed feels like x2**:
  - Cause: the clock was right, the legs were not. The fastest running clip covers 4 m/s; to follow a man at 8.6-9.5 m/s it was played up to 2.4 times as fast, about 4 strides a second where a sprinter makes about 2.2.
  - The legs now keep a man's rhythm (1.9 strides a second running, 2.4 sprinting) and each stride is up to 1.7 times longer (`CharacterAnimator.Pace` and `Lengthen` in `BodyPose.cs`; street match only). `StreetStance.Sheet` logs both numbers.
  - Play between parts 6 and 7: run 6.2 m/s (was 6.0, then 6.8), sprint 8.6 (8.4, 9.5); starts, stops and turns take longer than in either; passes, shots, tackles and dives in between. The follow-through of a kick is slower.
  - An own goal has no scorer and nobody celebrates: play restarts after 1.5 s, not 3.
  - Same measures as below: ordinary person won 35 / 19 / 8 of 40; AI against AI 122 to 117, 790-753 goals, 99 passes a match (86% good); 45 s demo 58.9 fps mean, p99 16.7 ms, two slow frames.
- **Part 9, asked for by the user: the keeper, more life in the players, pad faults**:
  - Lob button without the ball (triangle on the user's pad): held, the person's keeper comes out at the ball and goes down at the striker's feet; let go, he returns to his line. He can be dodged or lifted over. Lob towards goal lifts the ball over a rival keeper who is off his line.
  - With the ball in the keeper's hands the person now aims the throw (pass: short, lob: long); after 3.5 s he gives it by himself.
  - Dive: right side and height, a push-off, a slide, no turning in the air, `Leap` in `StreetView.cs` for high balls. He sets himself before a shot and sweeps up loose balls. Drill with pictures: `Haiba.exe -demo -film -keeper -shots DIR`.
  - Players: more lean when they change speed, a free man asks for the ball with an arm, a shooter rues a save or a post.
  - Pad faults found and fixed (the first of these was wrong and turned a good pad upside down: see part 11): up and down were swapped by default on plain USB pads; a button held after a panel or replay deafened the others; a pass pressed while the rival had the ball was played after winning it; a press during a dodge was lost; Start did not leave the pause; unplugging the pad did not pause. Buttons of the common "USB Gamepad" are shown by their marks. `-padtest`: 31 checks pass, with a made-up pad; the user's own pad was not plugged in that day.
  - Ordinary person won 33 / 16 / 9 of 40. Rival keepers first came out too often and rivals punished the person's keeper too well (8 of 40 on normal); `StreetSkill.Out` and `First` hold that now. AI against AI 129 to 111, 833-802 goals (6.8 a match). 45 s demo 59.3 fps mean, p99 19.8 ms, one slow frame at the start.
- **Part 10, the pad again, from the user's own hands** (80 s of the real pad's reports read while they played; the pad itself is healthy: one report, 8 ms, no gaps):
  - The shot button did nothing without the ball in 94% of presses while the rival had it; it now tackles, like the dodge button (26%).
  - Shots were weak: the user holds the button 0.2 to 0.34 s and the green began at 0.37. The bar now fills in 22 ticks, not 32 (green 0.26 to 0.34 s).
  - Pass held without the ball, stick at rest: he goes at the ball. Haiba button held before the meter is full counts when it fills; pressed too early, a line says so.
  - The game keeps the last two matches as pressed, on this computer only (`last-match.haiba`, `match-before.haiba` in persistent data). `HAIBA_MATCH=<file>` with the test `Every_press_of_a_kept_match` lists what each press did: use it first when a button "does nothing".
  - Ordinary person, now with the user's own shot timing, won 38 / 17 / 5 of 40.
- **Part 11, the direction buttons, and eleven picture techniques the user asked for**:
  - **Cause: up and down were the wrong way round on the user's pad.** Part 9 believed Unity gives -1 for up on a plain USB stick; it gives +1. The stick direction kept for that pad was also upside down. Evidence, from the kept matches played again by the game itself (`Haiba.exe -batchmode -nographics -again FILE`): without the ball the user's up/down push went toward it 20% and 24% of the time before the change, 49% and 47% in the two matches played after it on the real pad (left/right 46% and 73% before, 54% and 75% after).
  - `StreetControls` now takes up as +1 and does not believe an upside-down direction kept by parts 9 and 10; one taught on the buttons page from now on is kept under a new name (`way`). The old values are left in place.
  - `-padtest` now also builds a twin of the user's make of pad from its own USB description and sends raw reports: stick and cross, eight ways each, right within one frame, with the user's saved settings. The real pad was not plugged in.
  - Also changed: a man under a pushed stick is kept unless he is far from play (over 9 m, and another 5 m nearer), faces and runs where the stick points, and picks up faster after a change of man. (The numbers first given for this came from the .NET replay, see next line, and are withdrawn.) The price: the person must switch by hand more often.
  - **The .NET tests do not replay the user's matches faithfully**: the game runs on Mono, which rounds differently, and one bit off is soon another match (2-3 in .NET, 5-2 in the game). What `Every_press_of_a_kept_match`, `Does_he_go_where_the_stick_points` and `Is_the_stick_the_right_way_up` say about a kept match is therefore only a hint, also in part 10. Use `-again`, which writes every tick to `FILE.csv`, with a build of the code the match was played on. The goal replays inside the game are not touched by this: both run on Mono.
  - Picture, all in `game/Assets/Hadaf/Street/Look/`: noise-made surfaces with normal, roughness and occlusion maps (walls, court, cloth, skin), screen-space ambient occlusion, soft sun shadows, light under the skin, a true mirror of the scene in the puddles, moving water light on the far wall, in puddles and in a water basin on the near side, a Fresnel rim on players, ray-marched haze with lamp beams, ACES. The rooftop has its own pipeline assets (`Haiba_*`); the classic match keeps its own.
  - New menu row, Graphics: full, or light (no mirror, haze, occlusion or edge smoothing).
  - Cost at 1920x1080 on the user's computer, night, vsync off: 13.7 ms a frame with everything, 10.7 with none (haze 1.5, occlusion 1.1, mirror 0.7, edge smoothing 2.9). Budget 16.6. Night demo with vsync at 1600x900, tests running beside it: 58.9 fps mean, p99 26.4 ms.
- **After part 11, the user asked for a slightly slower game**: a match is played at 0.9 of its speed (`StreetGame.Tempo`), everything together, so players, ball, keepers and rivals keep their proportions. The match clock slows with it: 3:00 takes 3:20. The shot bar fills in 20 ticks (was 22), so the green comes after the same time under the thumb. Ordinary person, timed for the new pace, won 34 / 24 / 14 of 40. Street tests 27 passed, `-padtest` all passed, night demo 59.0 fps mean, p99 20.2 ms.
- **Part 12, the story "The Wall"** (`StreetStory.cs`, `StreetRivals.cs` in the simulation): title row "Story", five neighbourhoods one after another (Sea, Market, Hill, Citadel, Light), a talk before each match and after each win, and a restart that asks twice.
  - Each win gives a name back to the far wall of the court, and it stays there in every match. Names not yet won show as pale marks; the last place stays empty until the end. The progress is one number in the player's settings (`street.story`).
  - Each neighbourhood has its own way of playing, shirt colour, colour on the bar, and hour of the day. Quick matches keep the red Hill Block and the three levels.
  - Scripted ordinary person, 40 matches each: won 37 / 28 / 19 / 21 / 10. The third and fourth are about equal; the last two start with the meter on the rival's side. A script cannot say whether it is fun or fair to a person.
  - Checks: `-padtest FILE -story -seconds 4` plays a lost and a won match of the first chapter by the pad, then wipes the story and puts the player's own progress back; `-chapter 1..5` and `-won 0..5` are for pictures. Only the first chapter was played through to its end this way; the others were seen in demo matches and on the talk pages.
  - Frame time: with the names, without them and with them redrawn every frame: 21.8 / 22.0 / 21.6 ms in one run, so no measurable cost. The absolute numbers are higher than part 11's 13.7 ms because Roblox Studio was open on the computer; measure again with it closed.
- **Part 13, six picture techniques the user named** (2026-12-26). All made in code from noise, no imported pictures or models:
  - Procedural instancing, new (`Look/HaibaMany.cs`, `.shader`): about 11,000 leaves, blades, petals, windows and meter lamps, one draw call a kind, each placed by the shader from a buffer. Bougainvillea on the far corners, weeds, petals, the neighbours' windows (they were GameObjects before).
  - PBR textures: three more baked sets (`HaibaBake.shader`): bricks where plaster has fallen, glazed tiles along the foot of the walls, painted steel with rust; slope, roughness, occlusion, colour and metal each. Bricks keep clear of the names on the wall.
  - Emissive bloom, own settings for each hour. The haiba meter is also a line of lamps along the walls, in the two sides' colours, and it moves with the meter and beats while a side is lit.
  - Colour grading for each hour (`StreetLook.Grade`): exposure, contrast, white balance, shadows/midtones/highlights, vignette.
  - Planar reflections and volumetric light were there since part 11: the new things show in the puddles, and the lamp beams are stronger.
  - Cost at 1920x1080, night, vsync off, with Roblox Studio open: 15.6 ms with everything (small things 1.0, bloom 0.2, edge smoothing 3.7), 11.9 with the bench's older parts off. Budget 16.6, so little is left. Demo of the last chapter at 1080p with vsync: 57.1 fps mean, p99 33.3 ms (49.3 the day before, with other programs also running).
- **Part 14, the crowd** (2026-12-26). The flat cards on the rooftop are gone (classic mode still uses them); 236 jointed people stand there instead (`Look/HaibaCrowd.cs`, `.shader`), made in code:
  - One body drawn by number from a buffer; skin, build, shirt pattern, cap, head cloth, hair or bald, children, telephones and flares differ. Elbows and knees are bent in the shader.
  - They follow the ball with their heads, clap, fold their arms, lean in when the ball nears a goal, jump when their side scores or lights the haiba, and hold their heads when the other does. Rivals' people wear the rival's colour of that chapter.
  - Cloth weave, skin, rim light and shadows as on the players; they show in the puddles; phone lights and flares feed the bloom.
  - Three bodies: full (1,332 triangles) within 7 m, 764 beyond, 384 for shadows. To pay for them the haze takes 7 steps (was 10) and the mirror is 2/5 of the screen (was 1/2).
  - Cost, 1920x1080 at night with Roblox Studio open and taking about a quarter of the graphics chip: demo of the last chapter 52.6 and 51.8 fps mean, p99 33.3 ms (57.1 before the crowd); bench 17.4 ms with everything, over the 16.6 budget. The bench moves by about 1 ms between runs; "no crowd" saved 0.9 to 2.2. Not measured with Roblox Studio closed.
  - `-demo -crowd 1..5` puts the camera before them.
- **Part 15, a crowd that judges** (2026-12-26). `StreetFans.cs` keeps one number, 0 to 100, 50 at first (PlayerPrefs `street.fans`), for quick matches and the story alike.
  - A finished match moves it: won by one +10, by four or more +22, lost the same downwards, a draw 0; then up to 8 more or less for shots, men beaten and nutmegs against theirs. A match left before its end does not count.
  - Next match, ours and theirs on the stands: 7 and 119 at 0, 92 and 93 at 50, 194 and 43 at 100; whole crowd 184, 240, 281. Each seat has its own person, so only the difference comes or goes. The cheer at a goal is louder or quieter with it.
  - The result screen says how many come next and the change. `-fans N` starts from N; with it, and in demos, tests and pictures, nothing is kept.
  - Fixed on the way: the figures on the result screen showed `{shotsUs}` and the like, because placeholders must be lower case.
- **Part 16, duels, voices, pace, faces, one file** (2026-12-26). The user asked for all five, and that test runs never interrupt them: `tools/ci/hidden.ps1` runs a player on a Windows desktop of its own that is never shown, silent and at low priority. Use it for every run of the game.
  - Duels (simulation): two opponents who meet at more than 2.6 m/s jolt each other (`Bump`): the one who brought less speed gives way more, and has less grip for up to 13 ticks. Leaning on each other slows both a little. A body between the tackler and the ball shortens a standing tackle by 0.20 m; the ball is kept on the far foot. 53 bumps a match; levels won 36, 28 and 13 of 40 by the scripted player, the story's five 39, 29, 26, 18 and 7.
  - `StreetLimbs.cs` parts limbs that pass through each other, over the finished poses. Same 14 s demo: frames with limbs more than 4 cm inside each other 62 before, 15 after. Grazes are left, and team mates in a party can still overlap.
  - Sound: `StreetVoices.cs` makes two songs, clapping, whistles, a groan, the ball on the wall and body on body, in code. Each side sings when it leads or its haiba is up; ours fall quiet after a goal against us and whistle when two behind. Looked at as spectrograms only; nobody has listened to them yet. `-sounds DIR` writes them as files.
  - Pace: `StreetPace.cs` watches for missed frames and goes down in steps: cheap edges, 85 % without the dark of corners, 72 %, 64 % without haze and mirror; and up again when it goes well. Score and menus stay full size. On battery, night, 1920x1080: full 36.5 fps, last step 59.9. The first 5 to 10 seconds, while it finds its step, are not smooth. At 1600x900 at midday 57 to 58 from the start.
  - Faces: `StreetFace.cs` gives the still heads a jaw, corners of the mouth and brows (five shapes worked out at load); `HaibaPlayer.shader` paints lids, teeth and tongue. They blink, shout for goals, grit their teeth in a shot or a tackle, get angry when knocked, and grieve. `-demo -faces -shots DIR` shows every one.
  - One file: `tools/installer/make.ps1` makes `game/Builds/Haiba-Setup.exe` (129 MB) with the compiler that is part of Windows. For the present user, no administrator; uninstalling takes away only what it put there. Installed quietly to a test folder, played (`-padtest` passed) and removed; its window and shortcuts were not tried. It is not signed, so Windows will warn.
- The numbers from here down are part 7's.
- Scripted ordinary person, 40 matches of 3 minutes a level: easy 8.0-3.4 (won 36), normal 5.2-5.8 (won 14), hard 4.2-7.8 (won 6). With other timings of the celebrations normal gave 26 wins, so one run of 40 is a rough measure. A script cannot say whether it is fun.
- AI against AI, 240 matches: 110 to 128 wins, 753-772 goals (6.4 a match), 172 finished within two goals, 104 passes a match (85% good).
- Frame time, 60 s demo match at 1600x900 in a window: 59.4 fps mean, 99% of frames within 16.7 ms, two frames over 50 ms (both in the first moments), opens in 5.1 s. Earlier the same day builds with a 4096 court picture gave 28 to 50 fps; it went back to 2048 and 58 to 59 fps followed, though other programs on the computer may have played a part.
- Known gaps: arms and legs can still pass through another man in a close duel; faces do not move, also in celebrations; the rival rarely fills his meter against a person (0.1 ignitions a match on normal); the game reads the user's pad (VID_0810 PID_0001, 12 buttons) but nobody has played on it yet; sound has not been listened to; no link to the main game yet.
- Removed as no longer needed: `spikes/` (kept in the history, tag `m0`), three old player builds, the frame pictures of the drills and the shootout (made again by `run-shell.ps1 -Part`).
- **Part 17, drawing less and lighter, five neighbourhoods, every sound made** (2026-12-27). The user asked for twelve techniques. What each one is here and what it gave, against the part 16 build on this computer (1920x1080, night):
  - Frame rate at full size: no gain. Three runs each, by turns, without waiting for the screen: graphics 14.3, 15.0, 15.0 ms before and 14.7, 14.6, 14.6 after. The cost is in the pixels: smoothing of edges about 4 ms, haze about 2, mirror about 1 to 2. Fewer triangles do not change that on this chip.
  - Culling: people of the stands one by one against the view and the mirror's view; plants, windows and lamps in cells. Occlusion culling once, when a neighbourhood is built (`StreetMasonry`): it hides 10 to 50 of some 600 pieces and about half of the windows. `-seeall` leaves it out; in pictures with and without it nothing was missing.
  - Batching: `StreetMasonry` joins some 600 still pieces into 15 meshes. Quantization: 32 bytes a corner instead of 48. Trim sheet: caps, steps, poles, parapets (`HaibaBake`). Light baking: light of the sky and one bounce in each corner, and a picture for the court, worked out at the start.
  - Level of detail: players (Unity mesh LOD) and the crowd by height on screen. Impostors: far people and all in the mirror are cards whose pictures are made again while playing.
  - Object pooling: particles and sounds already were. The game's own Update leaves 114 bytes a frame, a tick of the simulation 5 (test `StreetGarbage`); the rest, some 13 KB, comes from outside it. Collections 23 to 17 a minute, spread out by the engine.
  - Tree shaking: the build parks the classic mode's Resources, takes only the clips in use and strips code: 325 to 160 MB, the installer 129 to 63. The files are put back at the end.
  - Sound: crowd bed, dense crowd, cheers, "ooh" and drums are now synthesised (`StreetVoices`); no recording is in the build. Nobody has listened to them yet: only levels and spectra were checked.
  - Procedural: `Rooftop.Quarter` grows the houses from the chapter's number, each neighbourhood with its own plaster, height, domes, tanks and washing. The page before a match looks out over it. 0.3 s to change.
  - Opening: 4.5 and 4.4 s before, 4.7 and 4.9 s after: the light is worked out then, and it costs that much.
  - `-lookout` holds the camera on the neighbourhood; `-sounds DIR` writes the sounds.
- **Part 18, own teams, own courts, a match that grows** (2026-12-27). Standard Arabic throughout and goal nets of cords (18a). Then:
  - Thirty men in six squads (`StreetSquad.cs`), each with a name, shape of head, skin, hair, eyes, brows, beard and marks; one star in each rival squad with a gift (`StreetRivals.Star`, `Gift`), in the story and the growing match only.
  - A court for each neighbourhood (`Rooftop.Grounds`): waves and a compass, a carpet, a peak, flagstones, rays; its own wall, goal frame and net.
  - "One on one, and growing" (`StreetTuning.Grow`): a keeper and one man a side, one more each 30 s, five seconds sooner for the side with more haiba. 10.4 goals a match between computer sides.
  - Three keepers with faces from the user's pictures: `tools/faces/bake.py` turns a face sheet into the shape of the head and one wrapped picture. **The baked faces and `New-3d/` are not in the repository**: which tool made the pictures, and under what licence, is not known yet. Without them the game paints these three like the others.
  - **All thirty men have a real anatomy** (the user judged the trial man, Murad, and asked for all of them, 2026-12-27): head, neck, arms, hands and legs of an MPFB 2.0.18 (MakeHuman, CC0) body, on our skeleton and in our kits. One keeper, one field player and one head are shared by all (`Street/Men/`, made by `tools/people`: `body.py`, `ours.py`, `man.py`, `export.py`); each man keeps his own shape, skin, hair, beard and marks. Faces: Murad, Ammar and Shihab from the pictures the user gave (`Street/Faces/`, on this computer only until their licence is known), the other 27 painted. No fingers move: the skeleton has none.
  - His own shadow lay on a face in steps (the shadow map is coarser than a face): heads take it from a little above the skin. The soft sky that is mirrored is worked out for each level of blur.
  - Speed, 1600x900 in the evening light, `-bench -brief`, by turns with other programs open: all ten new 16.88 and 16.70 ms (chip 12.1, 12.4), the older players 16.71 and 16.82 ms (chip 12.0, 11.7). Without lighter meshes for the distance it had been 18.42 against 16.71. Build 177 MB.
  - The haze is walked at a quarter of the size in six steps and laid over with one look at the distance of four neighbours (was a third, seven steps, four looks); no difference to be seen side by side.
  - The first match teaches itself (`StreetLesson`): one line at a time, the one that fits the moment, gone once done; nothing in the match changes. `-teach N` to check it.
  - Checked: Street .NET tests 32 passed; pad script ALL PASS in the match and in the story; courts, faces, menus and newcomers looked at in the built game. Full check 2026-12-27 03:14, before the MPFB trial: .NET 321 passed, 0 failed, 28 skipped; Unity EditMode 31 passed, 1 skipped; classic match with characters passed with matching replays. After all the men were made: .NET 321 passed, 0 failed, 28 skipped; Unity EditMode 31 passed, 1 skipped; pad script ALL PASS in the match and in the story.
- **Part 19, a menu like other games, and the first steps to a public version** (2026-12-29). The user asked for the menu.
  - First page: quick match, story, one on one and growing, settings, credits, quit, with a line saying what the lit row is. Settings hold the rival, length, hour, graphics, full screen or window, sound 0 to 10, language and buttons. Pages stand on the side the language starts from (`StreetHud.Page`); the pause and the story's page too.
  - Behind the first pages two sides play by themselves, seen from three seats by turns (`StreetGame.Exhibit`, `Sit`).
  - Version number: `tools/installer/VERSION.txt` (0.1.0), shown on the pages and in Windows' list of programs.
  - `StreetReport`: after a fault, or a time the game did not end by itself, a text file stays in the player's own `reports` folder; the first page says so and F8 opens it. Nothing is sent; the user's name and folder are taken out. `-crashtest DIR` to check.
  - The striped shadow on necks was the ambient occlusion drawn at a third of the size: it is left out when the camera is within 1.6 m of a head (`StreetPace.Near`).
  - Checked: pad script ALL PASS in the match (with the settings, the sound and a mouse) and in the story; every page looked at in both languages; full check 2026-12-29: .NET 321 passed, 28 skipped, Unity EditMode 31 passed, 1 skipped. Full screen or window was not switched in a run, because test runs stay out of sight.
  - Before going public: the licence of the three face pictures (they are not in the shared build), the name (a known television series is called the same; no game found in a quick search), Mixamo's full terms (its FAQ allows games), the itch.io page.
- **Part 20 (taken out again in part 21), ten techniques the user asked for** (2026-12-29): instancing, PBR materials, subdivision surface, inverse kinematics, cloth simulation, subsurface scattering, Rayleigh scattering, volumetric light, motion blur, ACES.
  - Already there, checked in the code and left as they were: instancing (`HaibaMany`, `HaibaCrowd`), PBR materials, light under the skin (`HaibaPlayer.shader`), volumetric light (`HaibaFog.shader`), ACES, and the simulated goal net.
  - Rayleigh scattering (`Look/HaibaAir.cs`): the colour of the sky is worked out from air, dust and ozone for the place of the sun (14 steps along each ray, 6 towards the sun, one small table an hour). Clouds, stars and the classic mode's sky stay painted. Distant houses fade towards the same horizon, and `HaibaFog.shader` adds the blue of the air itself. Sunset is exaggerated on purpose: more ozone and dust than in nature, for the violet.
  - Subdivision (`tools/people/smooth.py`): an edge of a man is cut in two, twice over, where the curve through it is more than 0.45 mm off the straight line; the new points lie on the curve and the old ones stay, so faces and pictures fit as before. Body 18,234 to 42,968 triangles, head 8,018 to 10,180; far men still use the simpler shapes. It is an interpolating scheme of our own, not Catmull-Clark.
  - Cloth (`StreetCloth.cs`): hems of shirt and shorts are rings of 12 and 2 x 7 weights on threads, with springs, gravity, wind and the thighs to push them; each is a bone, so shadows and reflections follow. Sleeves do not move yet.
  - Inverse kinematics: besides the feet on the ground and the hands on the ball, the front of the foot now goes to the ball at a kick and in a run with it (`StreetView.Feet`, `CharacterAnimator.SetStep`).
  - Motion blur: as long a shutter however long the frame, at most 0.5% of the picture (1.2% at first; the user asked for less), only at full size and with the full graphics (`StreetPace`).
  - `Men.fbx` is LFS-lockable: `git lfs lock` before an export.
  - Presentation only: nothing in the simulation, the AI, the physics or the controls was changed.
  - Checked 2026-12-29: .NET 321 passed, 28 skipped on purpose; Unity EditMode 31 passed, 1 skipped; pad script ALL PASS in the match (not rerun in the story). Seen by eye: men from four sides, sunset, midday, the first pages, strips of three shots, a match on the red court.
  - Speed at 1600x900, full graphics: 17.2 ms a frame (16.7 to 16.9 before). Later runs gave 18.0 and 19.1 ms while other programs kept the computer at 85 to 100%, so a clean measurement is still to be made. Motion blur by itself made no measurable difference.
- **Part 21, part 20 taken out at the user's request** (2026-12-31): the worked-out sky, cloth, foot to the ball, rounder men and motion blur are gone; `game/` and `tools/` are as in part 19 (`c84880c`). The work stays in git: `640fa33` and `569475a`.
  - Still in, because they are older than part 20: instancing, PBR materials, light under the skin, volumetric light, ACES. The user named them too; asked whether to take them out as well.
  - Checked: .NET 321 passed, 28 skipped on purpose; Unity EditMode 31 passed, 1 skipped; pad script ALL PASS in the match; a match looked at. 12.2 ms a frame at 1600x900 on a quiet computer (part 20 was only measured on a busy one, so the two do not compare).
- **Part 22, two people on one computer** (2026-12-31), the first step of the plan the user approved. First page, "Two players":
  - Against each other; the same one on one and growing; together against the computer. The court and the rival change from match to match. No gifts and equal sides when they play each other; the level counts only for the match together.
  - Simulation: `StreetMatch` now thinks in two pairs of hands (`Controlled`, `SideOf`, `HandOf`), not in one person a side. Together, a ball that comes to a man nobody holds falls to whoever played it, else to the nearer of the two; the two never hold the same man. Matches of one person are the same to the last bit as before (28 kinds and seeds printed before and after).
  - Hands: a pad and the keyboard, or two pads (`StreetControls`, each with his own; two pads of one make share their buttons). Each man's own marks: one arrow head or two. Either may pause; a pad pulled out stops the match. Two on one keyboard is not possible.
  - A match between two does not move the crowd and is not kept as last-match.haiba.
  - Scripted people, 60 matches against each other: 27-33 won, 2.5-2.4 goals. Together on normal, 24 matches: 6 won, 3.8-5.1; two poor scripts, so it says little about two friends.
  - Checks: `StreetTwoTests`; `-padtest FILE -two -seconds 14` (two made-up pads, then a pad and the keyboard).
  - Found by that script and mended: a start button still held when the pads changed hands counted as pressed again, so a pause ended or began by itself.
  - Checked 2026-12-31: .NET 328 passed, 29 skipped; Unity EditMode 31 passed, 1 skipped; pad script ALL PASS for one, for two and in the story; pages and matches looked at. Two real people have not played it yet.
- **Part 23, four dodges by the stick, each with its answer** (2026-12-31), the second step of the plan the user approved. Same button; what counts is where the stick points, seen from the rival nearest him (`StreetTrick`, all numbers in `StreetTuning`):
  - At him: between his legs. Both tackles miss it; a man standing still shuts his legs. Beside him: past him, as before; whoever waits for the end of it wins. Across: rolled; a foot misses it, a slide hooks round after it. Back: dragged away; a slide misses it, a foot does not.
  - A tackle that a dodge has taken the ball from does not win it with its last ticks any more.
  - The computer uses all four, answers each with what stops it, and reads habits: the more one side repeats a dodge, the more often the man in front shuts his legs or goes along with it.
  - Shown by a pose for the roll and the drag back, calls ("Rolled it!", "Dragged back!", "Legs shut!"), one more line of the first-match lessons (also for those who had finished them) and one in the pause help.
  - Checks: `StreetTrickTests` (a marker's five answers to each dodge; a scripted person who only ever uses one wins 25, 14, 11 and 10 of 40 against normal, one who mixes them 22); `-padtest FILE -tricks`, with `-film -close -shots DIR` for strips two ticks apart.
  - Checked 2026-12-31: .NET 330 passed, 29 skipped; Unity EditMode 31 passed, 1 skipped; pad scripts ALL PASS for the dodges, one, two and the story; all four looked at in strips. No real person has played it yet.
- **Part 24, each man his own strength, and a line-up before the match** (2026-12-31), the third step of the plan the user approved:
  - Four kinds (`StreetMen.cs`), each better at one thing and worse at another, in a person's hands too: runner (legs +5%), shooter (harder shot, wider green zone), dribbler (dodges again 35% sooner, open for less), defender (reaches 15 cm further for the ball). Four new men on the bench: Hamza, Tamim, Idris, Zaki; two of each kind in all.
  - The line-up page opens before a quick match and the growing one, and from the story's page before a match and the result; the four places are chosen from eight, nobody twice. It is kept on this computer (`street.line`). In a match the corner says whom he holds and what that man is.
  - The computer's side has no kinds of its own, only its way of playing and its star: with them too, an ordinary person won 19 of 100 at hard instead of 28 (400 matches each). Two people against each other get the same four kinds.
  - Balance over 240 matches a line-up at normal: from 54 of 100 won (dribblers and shooters) to 72 (defenders and shooters), 62 when all are alike. The scripted person dodges little, so dribblers may be worth more to a real one.
  - The line-up is part of the level number, so kept matches and replays stay true; older kept matches still play.
  - Checks: `StreetMenTests`; `-line N` for pictures. Checked 2026-12-31: .NET 334 passed, 29 skipped; Unity EditMode 31 passed, 1 skipped; pad scripts ALL PASS for one, two, the story and the dodges; pages, the four new men and a match looked at. No real person has played it yet.
- **Part 25, the neighbourhood cup and what it brings** (2026-12-31), the fourth step of the plan the user approved:
  - Six neighbourhoods (`StreetCup.cs`): three ties, the three winners and the best of the beaten, then a final. The others' results are drawn, the stronger the likelier. Rounds are played one level below the chosen one, at it, and one above. A draw is played again. The first we meet is one not beaten in a cup yet, while there is any.
  - Beating a neighbourhood brings its star to our bench, once: four outfield men and the Citadel's keeper. A star is as good as others of his kind without their weak side, and does not play against his own; one of ours stands in for him (`StreetMen.Against`). Each cup won brings another ball (gold, fire, sea, rose), chosen on the line-up page.
  - Leaving a cup match counts as a defeat, after asking once more. The cup is kept after every match (`street.cup`, `street.stars`, `street.cups`, `street.ball`), so it can be left between matches and taken up again. Closing the program in the middle of a match costs nothing.
  - A gold cup made in code stands beside the winners after a final.
  - Balance: the scripted ordinary person won 30 of 60 cups at easy and 11 of 60 at normal with our first four; 36 and 12 with every star, so the stars help little in its hands.
  - Checks: `StreetCupTests`; `-padtest FILE -cup -seconds 4` (a cup won, a new one left in the middle); `-stars 0..31 -cups N` for pictures. Checked 2026-12-31: .NET 338 passed, 29 skipped; Unity EditMode 31 passed, 1 skipped; pad scripts ALL PASS for the cup, one, two, the story and the dodges; pages and the cup looked at. No real person has played it yet.
- **Part 26, the day's challenge** (2026-12-31), the fifth step of the plan the user approved:
  - One short task a day (`StreetDaily.cs`), worked out from the date: nine kinds (goals, a quick goal, green-zone strikes, dodges, a nutmeg, a clean goal, a comeback, tackles, a goal while the haiba burns), each once in nine days, larger every other round. 35 to 90 seconds, at the chosen level, over as soon as it is done. As many tries as one likes; a day counts once.
  - Days in a row and in all are kept (`street.day.last`, `street.day.streak`, `street.days`); five days in all bring a violet ball. The date is the computer's own: changing it is possible and not guarded against.
  - How often the scripted ordinary person does each, of 40: at normal from 5 to 28, at hard from 3 to 25. It never strikes a volley, so a volley task was left out: it could not be measured.
  - Known: a kept match of the comeback task starts at 0-1, which the kept file does not say, so its replayed score is one goal off.
  - Checks: `StreetDailyTests`; `-padtest FILE -daily -day 0 -seconds 6`; `-day N`. Checked 2026-12-31: .NET 340 passed, 29 skipped; Unity EditMode 31 passed, 1 skipped; pad scripts ALL PASS for the challenge, the cup, two, the story and the dodges; the one-person script failed once on "button 6 sprints" (5.5 m/s) and passed the next two runs (8.2, 8.6), cause not found; pages looked at. No real person has played it yet.
- **Part 27, a deeper story** (2027-01-01), the sixth and last step of the plan the user approved:
  - The men speak (`StreetScenes.cs`): close up, with their faces, before and after each match of the story and after a defeat; an opening the first time. One button goes on, the other skips. The words are `street.scene.*` in both tables; the pages before a match keep only the advice on how they play.
  - Each neighbourhood asks a question, answered with a bold word or a calm one. Bold: the meter starts 0.2 to our side, and the crowd moves 6 more either way (up when won, down when lost). Three bold wins of five or more end the story the loud way, fewer the quiet way (`street.story.words`).
  - In the last half minute one of ours says a line, by the score.
  - Measured: the start of the meter does not change who wins (400 matches each way: 221 calm, 214 bold; also at 0.4, 0.6 and 0.8, of 500: 277, 273, 275 against 277). So the stake of a bold word is the crowd.
  - Checks: `StreetWordTests`; `-padtest FILE -story -seconds 4` (the whole way) and `-seconds 33` (the last half minute); the `-ui` tour has the scenes; `-words 0..31`. Checked 2027-01-01: .NET 341 passed, 29 skipped; Unity EditMode 31 passed, 1 skipped; pad scripts: ALL PASS for the story, its last half minute, the challenge, the cup, one, two and the dodges; scenes looked at. No real person has played it yet.
- **Part 28, a new front page and new colours** (2027-01-01), asked for by the user:
  - Lime white on cobalt, ochre for what counts, green for what is new: the colours of old Tunisian (Qallaline) tiles. Every page is a leaning sheet with a band of eight-pointed stars down its edge, all drawn in code (`StreetHud.Sheet`, `Mark`, `Slab`); no asset was imported.
  - The first page (`StreetHud.Home`): what one plays in large letters, settings, credits and quit small and side by side below (up and down go through all of them, left and right among the small ones).
  - The result, the cup won and the pages of the story moved from the middle to the side, so that the party, the trophy and the wall are seen; when a name is back the camera goes to it.
  - Ideas came from reading about Persona 5's menus (one ruling colour), players' complaints about EA FC's (too many steps) and Qallaline tiles; nothing was copied.
  - Checked 2027-01-01: .NET 341 passed, 29 skipped; Unity EditMode 31 passed, 1 skipped; all six pad scripts ALL PASS; the pages looked at in Arabic, the first, settings, buttons and line-up in English too. The frame rate of the menu was not measured. No real person has played it yet.

- **Part 29, from one page to the next without a jump** (2027-01-01), asked for by the user:
  - `StreetHud.Turn/Turned/Move`: the old lines leave (0.09 s), the new ones come in one after the other; the sheet stays, or runs in from its edge (pause) and out again. What is pressed counts at once, except under the curtain below (0.13 s).
  - `StreetGame.Glide`: between two pages that look at the same thing the camera goes over; `Dark`: before something else is shown the dark comes down over the roof, and only then is the work done.
  - Measured with `-turns time` at 1600x900: entering a chapter stopped the game for 0.88-0.93 s and coming back for 0.76-0.78 s. Neighbourhoods (`Rooftop.Town`), skies and their reflections are now kept once built: coming back takes 0.22 s. The first visit to a neighbourhood still takes 0.86 s, in the dark. Median 16.6 ms, 99% 23.6 ms.
  - `-turns DIR` writes every frame of the way through the pages. Memory used by the kept neighbourhoods was not measured.
  - Checked 2027-01-01: .NET 341 passed, 29 skipped; Unity EditMode 31 passed, 1 skipped; all six pad scripts ALL PASS (the one-person script had to wait for the curtain after a click: corrected in the script and run again); the changes of page looked at frame by frame in Arabic. No real person has played it yet.

- **Part 30, faces and hair** (2027-01-01), asked for by the user ("make the faces yourself in Blender"; MetaHuman does not suit this computer):
  - What was wrong, seen close: hair was one solid cap with a hard edge; brows and beards were flat shapes; a white painted line shone along the lower lid; the teeth were painted on a broken surface and looked like metal; the neck was long and the ears pointed.
  - `tools/people/looks.py` (new, all by formulas): a picture of skin (redder nose, cheeks and ears, darker round the eyes, lips, pores), a picture of single hairs (brows, beard, scalp, hairline), locks of hair, how shut in each point of the head is, the jaw's share of each point, and eight heads of hair made of cards over a dark mass. The two shaved ones are painted hairs on the skin. `older_hair.py` gives the heights they follow; `export.py` in Blender writes them into `Men.fbx`.
  - `HaibaHair.shader` (new): light runs along a hair in two bands. `HaibaPlayer.shader`: eyes, mouth and skin know exactly where they are, told by the mesh and no longer guessed from a place; the lips open for real, with teeth and tongue behind them.
  - The head sits 2 cm lower, the eyes are open a little more, ears are round. The ten older painted faces (`Men/Face_n.png`) are gone from the project.
  - The three men with faces from pictures keep their pictures and their older hair; they get the new mouth, ears and neck.
  - Speed at 1600x900, `-bench -brief`, one run: 14.2 ms a frame (graphics 12.4). There is no run of the same kind from just before to set beside it.
  - Looked at: the men of all five neighbourhoods and our first five from the front, four of the teams also from the side, shouting and angry, and a match from its usual camera. Not looked at: our four on the bench.
  - The story's pad script failed (5 checks, every time): the first visit to a neighbourhood builds it in one frame of about 1.15 s, the script counted that frame as waiting, and the game leaves out a press in the first quarter second of a line on purpose. The script now counts a long frame as the game does; then three runs out of three ALL PASS. In one run of five that frame took 6.2 s, right after a build; why was not found.
  - Checked 2027-01-01: .NET 341 passed, 29 skipped; Unity EditMode 31 passed, 1 skipped; the other five pad scripts ALL PASS. The .NET and EditMode tests were run before the correction in the script, which is the only change after them.
  - Known: hair does not move in the wind or when running; brows look a little heavy on some; the swept-back hair shows blocks of darker locks in front; the dyed grey hair has a beard like a flat dark shape; from the match camera the difference is small, it shows in close-ups, replays and the story.

- **Part 31, weight in the men's movement** (2027-01-01), asked for by the user; the match, the speeds, the AI and the controls are untouched (presentation only):
  - `Animation/Weight.cs` (new, rooftop only): the trunk hangs on a spring, so it comes after the feet when he sets off and goes on when he stops; the knees give when he brakes or turns; the shoulders turn with the stride and towards what he looks at; a knock twists him and he comes back. Standing, he brings his feet under him one at a time. Before, he could stand for half a second with a leg in the air, its foot held back at the place where it had last landed.
  - A foot let go no longer drags the leg back while the body runs on (`FootLock.Settings.LetGo`, off in the classic mode). The head keeps level when the body leans, and turns no faster than 420 degrees a second.
  - Every man carries himself his own way, from his name: length of step, how upright, arms, elbows (`StreetSquad.Manner`).
  - New check `-film -walk` (with `-demo -shots DIR`): one man goes a fixed way four times, a strip of pictures of each piece, and numbers. Feet sliding on the floor, cm each time, before and after: setting off 41/26, stopping 62/47, turning back 59/45, across 11/1, a tight circle 105/108, jog 4/0, sideways 16/29, standing 3/5. One run each; men start at a random step, so a few centimetres mean nothing.
  - Speed, `-bench -brief`, one run: 13.2 ms a frame (14.2 in part 30).
  - Checked 2027-01-01: .NET 341 passed, 29 skipped; Unity EditMode 31 passed, 1 skipped; all six pad scripts ALL PASS; looked at in strips of one man alone and of two matches. No real person has played it yet.
  - Known: in a tight circle the feet still slide about a metre, and sideways more than before. Keepers standing on their line use their own clip and have none of the stepping. The clips themselves are the same: what is missing is filmed movement.

- **Part 32, feet that do not slide** (2027-01-01), asked for by the user (tight circle and sideways; presentation only):
  - When the body had gone more than 25 cm from a foot held to the floor, the foot was dragged after it. Now (rooftop only, `FootLock`): a foot is held more readily and up to 50 cm, then let go, and a foot that has to travel over the floor is carried up to 4 cm above it.
  - `-film` now goes forward one sixtieth of a second a picture, whatever the computer does. Before, pictures were several ticks apart when it was slow, so the numbers of part 31 are not exact; these replace them.
  - `-film -walk`, four times round, one run each, part 31 / now, cm the feet slide each time: setting off 25/3, stopping 31/1, turning back 60/2, across 2/0, tight circle 123/0, jog 1/0, sideways 24/2, standing 5/1. No foot within 2 cm of the floor, share of the time: setting off 72/76%, turning back 56/70%, tight circle 72/83%, sideways 47/55%: part of what was sliding is now a foot in the air.
  - Checked 2027-01-01: .NET 341 passed, 29 skipped; Unity EditMode 31 passed, 1 skipped; all six pad scripts ALL PASS; looked at in strips of one man alone and of a match. Frame time was not measured again. No real person has played it yet.

- **Part 33, the keeper on his line** (2027-01-01), asked for by the user (presentation only, rooftop only):
  - His waiting and sidestep clips held him a few centimetres over the floor. He is now let down until the lower foot is on it (`Weight.cs` `Ground`), and has the steps, the weight and the held feet of the others (`CharacterAnimator.Stance`, set in `StreetPoses`), also while he goes from his stance into a run. Dives and catches are as they were.
  - New check `-film -walk 5` (with `-demo -shots DIR`): the keeper waits, shuffles slowly and fast, stops, comes out, goes back; four times round, one run each. No foot within 2 cm of the floor, share of the time, before / now: waiting 100/4%, slow shuffle 93/8%, stopping 99/7%, fast shuffle 87/25%, fast the other way 83/29%, coming out 89/81%, going back 85/80%. Feet sliding, cm each time: 0/2, 8/5, 3/4, 13/3, 33/6, 18/1, 10/1.
  - Known: turning a fast shuffle round still swaps the clip for its mirror, and an arm turns 67 degrees in one picture, as before; a leg now turns up to 51 in one picture there (17 before in the fast shuffle).
  - Checked 2027-01-01: .NET 341 passed, 29 skipped; Unity EditMode 31 passed, 1 skipped; all six pad scripts ALL PASS; looked at in strips of the walk and of low, middle and high dives. Frame time was not measured again. No real person has played it yet.

## Done (M3, 2026-12-12)
- Referee: offside (34 scenarios), fouls and cards by severity, advantage with call-back, a referee who can miss what it cannot see, Law 12.2.
- Layered football AI (`FootballBrain`): team, role, action and steering layers; goalkeeper; five formations and team instructions; five difficulty levels.
- 50-match 90-minute AI-vs-AI acceptance run: all six §6 ranges pass.
- Unity: the playable build uses the new AI and referee; `-difficulty 1..5`; HUD banners for cards, offside and advantage; AI debug overlays (F4/F5/F6); AI cost fixed and measured.

## Next three tasks
1. The user plays the story with the pad and says what feels good, bad, too easy or too hard.
2. Tune on that; faces that move; arms and legs that do not pass through in duels; sound with the user's ear.
3. Then: saves and the classic mode under one roof.

## Blockers (need the user)
- B-016: the user's real pad.
- B-011: reference A3 is temporarily missing.

## Latest metrics
- Tests (2026-12-26): .NET 317 passed; Unity EditMode 31 passed. At M5: UI pictures audit PASS at four sizes (`tools/ci/run-ui-shots.ps1`); player checks PASS (`tools/ci/run-match.ps1`, `tools/ci/run-shell.ps1` with its parts).
- AI acceptance (50 × 90 min): goals 3, shots 21, possession 0.517, pass completion 0.793, fouls 21.5, idle 0.
- Benchmark (on battery, not comparable with M2; two 300 s runs): 290 / 281 fps; sim incl. AI p99 616 / 1,005 µs (budget 1,500); frames over 50 ms 0 / 3 (B-017).

## M2 summary (2026-12-11 to 2026-12-12)
- Playable graybox build with control, passing, shooting, tackling, match flow, HUD in English and Arabic, recording and replay, generic pad support. Full-match benchmark on mains power: 323.9 fps, sim 134 µs/tick; 8 frames over 50 ms (B-017).

## Earlier (M1, 2026-12-11 first part and before)

- **M0 approved.** ADR-001 (Unity 6 URP, C#) and ADR-002 (working title Hadaf / هدف) accepted.
- `docs/roadmap.md` with M1 exit criteria, written before work started.
- .NET SDK 10.0.405 installed (user-level) and logged.
- **Simulation core** `packages/com.hadaf.simulation` (no engine references):
  - Vec3;
  - PCG32 RNG;
  - state hasher;
  - quantised commands;
  - typed event bus with the §6 events;
  - JSON config (`data/config/`);
  - ball model v1 with surfaces and swept post/bar collision;
  - match skeleton;
  - scripted bot.
- **Unity project `game/`** with 13 module assemblies plus EditMode tests. Simulation-layer modules have no engine references; this is enforced by a test.
- **Local CI:** `tools/ci/run-tests.ps1` runs .NET 17/17 and Unity 3/3 (2 diagnostics skipped on purpose); results in `docs/metrics/tests-latest.md`.
- **Findings fixed:**
  - the net pulled the ball through the post;
  - three tests did not match their sources;
  - rolling resistance recalibrated to the FIFA band.
- **ADR-003:** determinism is per runtime. Mono and CoreCLR differ by 1 ULP from tick 1.

