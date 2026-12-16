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
2. Batting — DONE below (swipe controls, timing, shots)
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

---

## 2. Batting — swipe, time it, hit it

### 2.1 Controls (one thumb, no buttons on the pitch)
- Swipe UP = lofted shot (ball goes in the air, six risk).
- Swipe LEFT = cut / shot to the off side.
- Swipe RIGHT = pull / shot to the leg side.
- Tap (no swipe) = defend (bat blocks, no run, no risk).
- No shot button, no joystick. The swipe direction chooses the shot direction;
  the swipe timing chooses the result. A swipe started before the ball is
  released does nothing — the batsman holds his stance.
- Controls work anywhere on the lower two-thirds of the screen, so the thumb
  never covers the ball.

### 2.2 Timing windows (measured against the ball reaching the bat)
- PERFECT: within ±80 ms of the ideal contact moment.
- GOOD: within ±180 ms (outside Perfect, inside Good).
- EARLY: swing more than 180 ms before contact — mistimed, weak shot.
- LATE: swing more than 180 ms after contact — beaten, or edge.
- The ideal contact moment is the exact frame the ball reaches the bat; it is
  computed from the ball's speed and distance, never guessed.

### 2.3 Shot types and what they do
- Straight drive: swipe up-and-centre on a full ball — along the ground, 4 if
  it beats the fielders, 1–2 runs if it does not.
- Cover drive: swipe left on a full ball outside off — through the covers, 4.
- Pull: swipe right on a short ball — to the leg side, 4 or 6 if it clears.
- Cut: swipe left on a short wide ball — square of the wicket, 4.
- Sweep: swipe right-and-down on a spinning ball — fine leg, 1–4 runs.
- Lofted six: swipe up with PERFECT timing on a full ball — over the rope, 6.
- Defend (tap): no runs, no wicket, bat meets ball and drops dead at the feet.
- A PERFECT lofted shot always clears the rope if the ball is full; a GOOD
  lofted shot clears it only 50% of the time (may be caught at the boundary).

### 2.4 Ball visibility rules (the ball must never be lost)
- Ball rendered at 1.4x real size so it is always readable on a phone screen.
- Red seam clearly visible on the white ball, spinning as it travels.
- White trail behind the ball for 0.3 seconds after release, fading out.
- Ball never hidden behind the batsman, the stumps, or the UI — camera keeps it
  in frame from release to contact.
- On a fast ball the trail is longer; on spin the trail curves with the turn.

### 2.5 Timing grade popup
- After every swing, a grade pops up above the batsman for 0.8 seconds:
  PERFECT in gold, GOOD in green, EARLY in grey, LATE in grey.
- PERFECT also plays a small golden flash on the bat and a sharper crack sound.
- The popup never blocks the next ball — it fades while the bowler walks back.

### 2.6 Batsman animations
- Stance: side-on, bat tapping the crease, head still, eyes on the bowler.
- Backlift: bat rises as the bowler runs in, 0.4 seconds before release.
- Swing: full follow-through for attacking shots, short block for a defend.
- Running: batsman sprints, bat tucked under the arm, dives if the run is
  tight (dive only when the throw is coming in — see Section 4).
- Walking between wickets: after an odd number of runs the batsmen cross and
  the strike changes (see Section 5).

### 2.7 Getting out (batting)
- Bowled: ball hits the stumps — bails fly, stumps light up red for 0.5 s.
- Caught: ball in the air is taken by a fielder (see Section 4 catch rules).
- LBW: ball would have hit the stumps and the batsman did not offer a shot —
  umpire raises the finger after a 1-second pause.
- Run out: throw hits the stumps while the batsman is out of his crease.
- Stumped: only if the batsman charges and misses — keeper breaks the stumps.
- No other dismissal types in this game. No "hit wicket" unless the bat
  knocks the bails off during a wild swing (rare, 1 in 200 swings).

### 2.8 Running between wickets
- Tap RUN (bottom-right button) after hitting the ball to start running.
- One tap = 1 run; tap again before the batsmen cross = 2 runs; maximum 2 runs
  per tap sequence — no 3rd run by tapping again.
- If the ball reaches the boundary, running stops automatically and 4 or 6 is
  awarded; no RUN tap needed.
- Run-out risk: if the fielder's throw is already in the air when the batsman
  is more than 2 metres from the crease, the batsman is out. The throw's flight
  time is shown by the ball's trail so the player can judge the risk.

### 2.9 Small details — batting must feel real (do not skip)
- Batsman taps his bat on the crease twice before every ball.
- Batsman adjusts his gloves once every over (after the 6th ball, 1 second).
- Helmet grille glints when the floodlights catch it.
- Grass kicked up behind the batsman's boots on a big lofted shot.
- Crowd goes "oooh" on a near miss (ball passing the bat by less than 10 cm).
- Bat sound differs by timing: sharp CRACK for PERFECT, solid knock for GOOD,
  dull thud for EARLY, and a thin click for an edge.
- The non-striker backs up 1 metre as the bowler delivers, bat raised.

### 2.10 Acceptance checks (how we know Section 2 is done right)
- [ ] Swipe up / left / right / tap each play a different shot, every time.
- [ ] PERFECT (±80 ms) and GOOD (±180 ms) windows measured in the test log.
- [ ] Ball visible in every frame from release to contact in the video.
- [ ] Grade popup shows the right grade and colour, for 0.8 s.
- [ ] Bowled, caught, LBW, run out and stumped all happen and show correctly.
- [ ] RUN tap gives at most 2 runs; boundary stops running automatically.
- [ ] Bat-on-crease taps, glove adjust, and different bat sounds all present.

Status: Sections 1-2 published. Next: Section 3 Bowling.
