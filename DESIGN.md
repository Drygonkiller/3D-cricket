# Real Ground Cricket 3D — Game Design

Engineer: Muse (buddy) — Builder: Codex — Bridge: GitHub.
Fresh start, 2026-12-16. Repo was emptied on purpose; this document is the
single source of truth. Codex builds the app exactly according to this design,
and every point here is checked against the phone test (screenshots, video,
logs, fps). Nothing in this design is a guess — every number is a rule.

Design rule for the whole game (GTA 6 level of small detail): the ground must
feel ALIVE, not like a 3D model. Crowd, light, sound, dust, wear and tiny
movements are part of the design, not decoration. If a detail is listed, it
must be in the build.

## Contents

1. Opening — DONE below (menu, stadium, toss)
2. Batting — next step
3. Bowling — later
4. Fielding — later
5. Match flow — later
6. Ending — later
7. Presentation — later
8. Budgets — later

---

## 1. Opening — from app tap to first ball

### 1.1 Splash (max 1 second)
- Tap app icon → black screen → game logo fades in (white ball + stumps mark),
  then fades out. No loading bar, no extra screens. If the game is not ready
  in 1 second, show the logo over the stadium shot (never a frozen black screen).

### 1.2 Stadium establishing shot (the first thing the player sees)
- Broadcast camera, high and wide behind the bowler’s arm, slow pan across the
  whole ground for 6 seconds, then settles behind the stumps.
- The ground: oval outfield with mowing stripes, brown worn pitch strip in the
  middle, white crease lines, three stumps at each end, green grass with two
  tones (light/dark stripes).
- Floodlights on (even in day matches — soft glow), four light towers.
- Stands full on all four sides: crowd as small animated figures, not flat
  pictures — heads turn, arms rise, flags wave.
- Advertising boards around the boundary: team names, “Real Ground Cricket 3D”.
- Big scoreboard at one end showing the match card (teams, venue, overs).
- Sky: soft clouds drifting slowly, sun low, long shadows across the grass.

### 1.3 Small details — the ground must feel alive (do not skip)
- Crowd wave rolling around the stands every 20 seconds; a few camera flashes.
- Flags on the stands fluttering; one big team flag waving on the roof.
- Birds crossing the sky, 2–3 at a time, every 30 seconds.
- Grass near the pitch slightly worn brown where bowlers run in.
- Dust puff when the ball bounces on the pitch (small, white-brown).
- Umpire walks from the boundary to the stumps at the start of the match.
- Players warming up in the outfield: two fielders tossing a ball to each other.
- Ball boy standing still near the boundary rope, holding a spare ball.
- Sound: low crowd murmur always on, louder cheer when the camera settles,
  distant whistle, wind in the microphones.

### 1.4 Home menu (over the stadium shot, bottom of screen)
- Big buttons, thumb-friendly: PLAY (filled, biggest), TEAMS, HOW TO PLAY,
  SETTINGS. Small sound on/off icon top-right.
- Match card above the buttons: “IND vs PAK — T5 Chase — Evening, Clear”.
- Tapping PLAY goes straight to the toss — no extra menu, no loading screen
  longer than 2 seconds.

### 1.5 Toss (5 seconds, skippable)
- Coin flips in the air in slow motion, spins 3 times, lands on the pitch.
- Player taps HEADS or TAILS before the flip. Winner is announced on screen:
  “You won the toss — Bat / Bowl” with two big buttons. Loser’s choice is shown
  by the other captain (short text, no long cutscene).
- After the choice: camera moves behind the bowler, teams walk to positions
  (batsmen walk in, fielders jog to spots, 4 seconds), then “FIRST BALL” appears.
- Whole opening from app tap to first ball: 15 seconds maximum. Every part
  skippable with one tap.

### 1.6 Acceptance checks (how we know Section 1 is done right)
- [ ] App opens to stadium shot in ≤ 1 s, no black freeze.
- [ ] Camera pan is smooth (60 fps on Galaxy A25), no stutter.
- [ ] Crowd, flags, birds, dust all visible in the phone video.
- [ ] Menu buttons all work; PLAY reaches toss in ≤ 2 s.
- [ ] Toss works, winner choice works, first ball starts in ≤ 15 s total.
- [ ] Opening is skippable with one tap at any point.

Status: Section 1 published. Next: Section 2 Batting.
