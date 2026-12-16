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
3. Bowling — DONE below (run-up, aim, ball types)
4. Fielding — DONE below (chase, catch, run-out)
5. Match flow — DONE below (T5, chase, Super Over)
6. Ending — DONE below (result, highlights, scorecard)
7. Presentation — DONE below (cameras, replays, sound)
8. Budgets — DONE below (hard performance limits)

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

---

## 3. Bowling — run-up, aim, release

### 3.1 Bowler run-up animation (10 steps, speed builds)
- The bowler starts at the top of his mark, 10 steps from the crease.
- Steps 1–3: slow jog, arms loose, head up, looking at the batsman.
- Steps 4–7: speed builds, arms pumping, crowd murmur rises.
- Steps 8–10: full sprint, jump at the crease, arm rotates over the top.
- Whole run-up takes 2.5 seconds from first step to release, never faster,
  never slower — the batsman reads the rhythm.
- Different bowlers, same 10 steps: fast bowlers take longer strides, spinners
  take short quick steps, but the count is always 10.

### 3.2 Aim — drag to set line and length
- Before the run-up starts, the player drags a finger on the pitch to move a
  glowing circle — the target where the ball should land.
- The circle shows line (off stump, middle, leg) and length (full, good length,
  short) at the same time; dragging left/right moves the line, up/down moves
  the length.
- The circle stays visible for 1 second after the drag ends, then fades as the
  bowler starts running — the player has already committed.
- If the player does not drag, the ball lands on a default good length on off
  stump — never a random ball.
- Aiming takes at most 3 seconds; if the player waits longer, the bowler runs
  in anyway with the last aim shown.

### 3.3 Release timing — tap at the green zone
- During the run-up a vertical meter appears on the right side of the screen
  with a green zone in the middle (30% of the meter) and red zones above and
  below it.
- The player taps RELEASE when the moving marker is inside the green zone.
- Green zone tap: ball lands exactly on the glowing circle, full pace and turn.
- Red zone tap (too early or too late): ball lands 0.5 m away from the target
  in a random direction — a bad ball the batsman can punish.
- No tap at all: the bowler releases late automatically, ball lands short and
  wide — the worst ball.

### 3.4 Ball types (each with speed and turn numbers)
- Fast: 135–145 km/h, no swing, straight, bounces high. The stock ball.
- Inswing: 130–140 km/h, swings 0.5–1.0 m into the batsman in the air.
- Outswing: 130–140 km/h, swings 0.5–1.0 m away from the batsman in the air.
- Seam: 125–135 km/h, moves 0.3–0.6 m off the pitch after bouncing, either way.
- Off-spin: 80–90 km/h, turns 0.5–1.2 m from off to leg after bouncing.
- Leg-spin: 80–90 km/h, turns 0.5–1.2 m from leg to off after bouncing.
- Googly: 80–90 km/h, looks like a leg-spin in the hand, turns the other way
  (off to leg) — the batsman reads it wrong unless the timing is PERFECT.
- Slower ball: 105–115 km/h, looks fast in the run-up, arrives 0.2 s late.
- Yorker: 135–145 km/h, lands at the batsman's toes (within 0.5 m of the
  crease) — hard to hit, easy to miss and be bowled.
- Bouncer: 135–145 km/h, lands short, rises to shoulder height — batsman must
  duck or pull; a pull mistimed is a catch.
- The player picks the ball type before the over starts (one type per over in
  this game, shown on the score bug) — no mid-over switching.

### 3.5 Physics (how the ball moves after release)
- Swing in the air: 0.5–1.5 m sideways, curving smoothly, stronger in the
  first half of the flight, straighter near the bat.
- Seam off the pitch: 0.3–0.6 m sideways in the 0.2 seconds after bouncing.
- Spin turn: 0.3–1.2 m sideways after bouncing, depending on the bowler and
  the pitch wear (more turn in the 4th and 5th overs).
- Bounce height by length: full ball bounces to knee height, good length to
  waist height, short ball to shoulder height, bouncer to head height.
- The ball's speed is shown on the score bug for 2 seconds after each ball
  (e.g. "142 km/h").

### 3.6 Bowler animations
- Jump at the crease: both feet off the ground for 0.2 seconds at delivery.
- Arm rotation: full circle over the top for fast bowlers, quick round-arm
  for spinners.
- Follow-through: bowler runs 3 steps past the stumps after release, then
  turns and walks back to his mark.
- Appeal: on an LBW or bowled shout the bowler jumps, both arms up, and
  shouts for 1 second while the fielders gather around him.

### 3.7 Small details — bowling must feel real (do not skip)
- Bowler shines the ball on his trousers before every over (2 seconds).
- Run-up foot marks appear in the grass and stay there for the whole innings.
- Sweat on the bowler's forehead in the close-up camera after a fast over.
- Ball boy hands a new ball to the umpire at the start of each over.
- Crowd hushes as the bowler runs in — murmur drops by half for 2 seconds.
- The bowler's shadow stretches long across the pitch in the evening light.
- Umpire at the bowler's end steps aside 1 metre as the bowler passes him.

### 3.8 Acceptance checks (how we know Section 3 is done right)
- [ ] Run-up is always 10 steps and 2.5 seconds, for every bowler type.
- [ ] Dragging the glowing circle changes the landing spot exactly as aimed.
- [ ] Green-zone tap lands on target; red-zone tap lands 0.5 m off.
- [ ] All 10 ball types bowl at their stated speed and turn numbers.
- [ ] Swing, seam and spin move the ball by the stated metres.
- [ ] Ball speed shows on the score bug after every ball.
- [ ] Shine-ball, foot marks, hush and ball-boy handover all visible.

---

## 4. Fielding — chase, catch, run-out

### 4.1 The field (9 fielders + keeper, from the field setting)
- 11 players on the field: 1 bowler, 1 wicket-keeper, 9 fielders.
- Field positions come from the field setting chosen before the over: attacking
  (3 slips, gully, short leg), balanced (2 slips, point, cover, mid-off,
  mid-on, fine leg, third man), or defensive (no slips, deep fielders on the
  boundary).
- Every fielder stands at a marked spot — never in a random place, never two
  fielders on top of each other. The spots are shown for 1 second when the
  over starts, then the fielders jog to them in 2 seconds.
- The keeper stands 1 metre behind the stumps for fast bowling, 5 metres back
  for spin, crouched and ready.

### 4.2 Chase — fielder runs to the ball with real speed
- When the ball is hit along the ground, the nearest fielder runs to cut it off.
- Fielder running speed: 7 metres per second — a ball hit at 20 m/s beats him
  to the rope unless he starts within 10 metres of the ball's line.
- The fielder runs in a straight line to where the ball WILL be, not where it
  is now (he reads the line, like a real fielder).
- Dive when close: if the fielder gets within 2 metres of the ball, he dives
  — dust puff, grass stain on his shirt, ball stopped dead. A dive saves 1 run
  half the time and stops a certain boundary 1 time in 3.
- If the ball beats the fielder to the rope, it is 4 runs — no chasing after it.

### 4.3 Catch — timing circle mini-game on high balls
- When the ball goes in the air, a timing circle appears over the fielder
  under it: a ring shrinking toward a white circle.
- The player taps CATCH when the ring is inside the white circle (within
  ±150 ms) — the catch is taken cleanly, fielder holds the ball up.
- Tap too early or too late: the ball bursts through his hands and drops —
  dropped catch, batsman survives, and the crowd groans.
- Easy catches (ball straight to the fielder, slow) have a wide white circle;
  hard catches (running, diving, or at the boundary) have a narrow circle.
- A catch at the boundary: if the fielder's foot touches the rope while
  holding the ball, it is 6 runs, not a wicket — the rope line glows red in
  the replay.

### 4.4 Run-out — throw to the stumps
- After the batsmen run, the fielder picks up the ball and throws at the
  stumps at the end the batsman is running to.
- Throw speed: 25 m/s. The ball's flight time is real — the player can see
  whether the batsman will make it.
- Keeper collects the throw 0.5 metres in front of the stumps and breaks them
  in one motion; the bails fly off and light up red for 0.5 seconds.
- If the batsman is inside his crease when the bails come off, he is safe —
  the umpire shakes his head and the game goes on.
- Direct hit (throw hits the stumps without the keeper touching it): bails
  fly, 0.5 seconds faster than a keeper collection — the batsman has less time.

### 4.5 Boundary save — fielder slides at the rope
- If the ball is heading for the rope and a fielder is within 5 metres of it,
  he slides feet-first at the rope, kicking up a line of grass and dirt.
- A successful slide stops the ball 1 metre inside the rope — 2 runs instead
  of 4, and the crowd applauds.
- A slide that starts too late: the fielder's foot slides over the rope while
  touching the ball — 4 runs, and the replay shows the foot on the line.

### 4.6 Celebrations
- Wicket: the bowler runs with both arms up, fielders rush in from 10 metres
  away, high-fives all round, crowd roars for 3 seconds.
- Big catch: the fielder holds the ball high, jumps once, teammates pat his
  back.
- Run-out: the fielder who threw points at the stumps, keeper raises the ball.
- Celebrations last 3 seconds maximum, then the game moves on — no long
  cutscene ever blocks the next ball.

### 4.7 Small details — fielding must feel real (do not skip)
- Fielder claps twice to encourage the bowler before every ball.
- Keeper crouches low and shuffles side to side as the bowler runs in.
- Slip fielders rub their hands together before the ball is bowled.
- Grass stains stay on a fielder's shirt for the rest of the innings after a
  dive — the stain does not wash off between overs.
- Every fielder's shadow moves with the sun across the match (see Section 7).
- The 12th man stands at the boundary with towels and drinks, waving at the
  crowd between overs.

### 4.8 Acceptance checks (how we know Section 4 is done right)
- [ ] 9 fielders + keeper stand at the right spots for each field setting.
- [ ] Fielder chase speed is 7 m/s and dives happen within 2 m of the ball.
- [ ] Catch timing circle works: ±150 ms tap = catch, mistimed tap = drop.
- [ ] Boundary foot-on-rope is 6 runs, shown clearly in the replay.
- [ ] Run-out: throw at 25 m/s, bails fly, safe/not-out judged correctly.
- [ ] Boundary slide saves 2 runs instead of 4 when it succeeds.
- [ ] Celebrations last ≤ 3 s; claps, keeper shuffle, grass stains all present.

---

## 5. Match flow — T5: five overs, chase the target

### 5.1 Format (T5 — short, sharp, always a result)
- Each side bats for 5 overs: 30 balls per innings, 60 balls in a full match.
- A full match lasts 10–12 minutes including the innings break — never longer.
- First innings sets the target; second innings chases it. No second chance,
  no rematch inside the same match.
- All 11 players bat if needed; the innings ends after 5 overs or 10 wickets,
  whichever comes first.

### 5.2 Innings 1 — setting the target
- Team A bats first, 5 overs. Every run counts toward the target Team B must
  chase: target = Team A score + 1 run.
- After the 5th over (or the 10th wicket), the innings break screen appears
  for 5 seconds: "TARGET: 47 — Required: 9.4 per over".
- The score bug during innings 1 shows runs/wickets, overs bowled, and run
  rate — no target yet, because there is none.

### 5.3 Innings 2 — the chase
- Team B bats, chasing the target in 5 overs.
- The score bug now shows the target, runs needed, balls left, and required
  run rate — updated after every ball, never stale by more than 0.5 seconds.
- If Team B passes the target: match ends at once, "won by 3 wickets" (wickets
  in hand) — no extra balls bowled.
- If Team B is bowled out below the target: Team A wins by runs.
- If the scores finish level after 5 overs: TIE → Super Over (see 5.6).

### 5.4 Score bug (top-left, always visible)
- Line 1: team short names and score — "IND 42/2" — batting team in green.
- Line 2: overs — "3.2/5" — plus current run rate "8.4" and, in the chase,
  required rate "9.4" and "5 needed off 10 balls".
- Line 3 (small): batsmen scores — "Rohit 18(11) • Rahul 9(7)" — and bowler
  figures — "Bumrah 1-12 (2 ov)".
- The bug never covers the ball, the batsman, or the stumps — it sits in the
  top-left corner, 10% of the screen width.

### 5.5 Over summary card (after each over, 3 seconds)
- A card slides up after the 6th ball of every over: runs scored in the over,
  wickets lost, best shot of the over (e.g. "Best: lofted six, 4th ball"), and
  the bowler's figures so far.
- The card disappears by itself after 3 seconds or with one tap — it never
  blocks the next over.
- After the 5th over of an innings, the card becomes the innings summary
  instead (total, top scorer, best bowler).

### 5.6 Tie = Super Over (1 over each, sudden death)
- If scores are level after 5 overs, a Super Over is played: each side bats
  1 over (6 balls), highest score wins.
- The Super Over reuses all the same rules — same timing windows, same
  fielding, same running — nothing new to learn.
- If the Super Over is also tied, the team that hit more sixes in the whole
  match wins; if still tied, more fours; if still tied, the match is a draw
  and both teams share the result screen.
- Super Over takes 2–3 minutes. No D/L, no rain, no abandoned matches — ever.

### 5.7 Small details — match flow must feel real (do not skip)
- The big stadium scoreboard updates in sync with the score bug — same score,
  same over, within 0.5 seconds.
- Batsmen cross on odd runs (1 or 3); the strike changes and the new striker's
  name flashes on the score bug for 1 second.
- A new batsman walks in from the pavilion with his name on screen for 2
  seconds ("Rahul walks in — 0(0)").
- At the innings break, the 12th man runs drinks out to the fielders.
- The crowd's noise follows the match: louder when the required rate climbs,
  silent for 2 seconds before the last ball of a close chase.
- The umpire signals a four (both arms out) and a six (both arms up) for 1
  second, in time with the score bug updating.

### 5.8 Acceptance checks (how we know Section 5 is done right)
- [ ] A full T5 match is 5 overs per side, 10–12 minutes total.
- [ ] Target = innings 1 score + 1; chase ends the moment the target is passed.
- [ ] Score bug shows runs, wickets, overs, run rate, required rate, target —
  all correct after every ball.
- [ ] Over summary card shows runs, wickets, best shot; auto-closes in 3 s.
- [ ] Tie triggers a Super Over; second tie goes to sixes, then fours.
- [ ] Stadium scoreboard and score bug always agree within 0.5 s.
- [ ] New batsman walk-in, strike change, umpire signals all work.

---

## 6. Ending — result, heroes, and the next match

### 6.1 Result screen (the moment the match ends)
- The result appears in big letters across the centre of the screen within
  1 second of the last ball: WIN in green, LOSE in red, TIE in gold.
- Under it, the margin in plain words: "won by 12 runs" or "won by 3 wickets"
  or "Match tied — Super Over won by 4 runs".
- The winning team's colour washes across the screen; the losing team's
  colour fades to grey.
- The result screen never appears before the last ball is dead — no early
  result, even if the target is passed (the winning run must be completed).

### 6.2 Man of the match
- One player is picked automatically: the best batsman (most runs, then
  highest strike rate) or the best bowler (most wickets, then fewest runs) —
  whichever performance is bigger by the match rating formula.
- A photo-style card shows the player, his team, and his figures: "Rohit —
  34(19), 4 fours, 2 sixes" or "Bumrah — 3-14 (2 overs)".
- The card slides in 1 second after the result, with a gold border and a
  small trophy icon. It stays until the player taps a button.

### 6.3 Highlights reel (best 3 shots, slow motion)
- The game picks the best 3 moments automatically: the biggest six, the best
  catch, and the best wicket (or the best 3 shots if no wickets fell).
- Each highlight replays in slow motion for 3 seconds with the broadcast
  camera angle, then cuts to the next.
- The reel is skippable with one tap at any time — no forced watching.
- After the reel, the full scorecard button appears.

### 6.4 Full scorecard
- Every batsman: runs, balls, fours, sixes, and how he got out ("c Smith
  b Bumrah", "run out", "not out").
- Every bowler: overs, runs, wickets, economy.
- Fall of wickets: "12-1 (Rahul, 1.2 ov), 28-2 (Kohli, 2.5 ov)".
- The scorecard scrolls if it is longer than the screen — all 11 batsmen and
  all bowlers are listed, none hidden.
- A "SHARE" button copies the result as text ("IND 58/3 beat PAK 57/6 by
  7 wickets — Real Ground Cricket 3D").

### 6.5 Buttons after the match
- REMATCH (biggest, filled): same teams, same venue, straight to the toss in
  3 seconds.
- NEXT MATCH: new opponent, new venue, new toss.
- HOME: back to the home menu over the stadium shot (see Section 1).
- All three buttons work from the result screen and from the scorecard.

### 6.6 Small details — the ending must feel real (do not skip)
- Confetti in the winning team's colours falls over the ground for 5 seconds
  on a win — from the stands, not from nowhere.
- Players from both teams shake hands in a line at the end, 4 seconds.
- The losing captain walks off slowly, head down, bat under his arm.
- The crowd chants the winning team's name for 5 seconds ("In-di-a!
  In-di-a!").
- On a series win (3rd win in a row against the same opponent), a short
  trophy-lift cutscene plays: captain lifts the trophy, team jumps, 5 seconds,
  skippable.
- The stadium lights dim by half 10 seconds after the result, as if the
  ground is closing for the night.

### 6.7 Acceptance checks (how we know Section 6 is done right)
- [ ] Result (WIN / LOSE / TIE) shows within 1 s of the last ball, with the
  correct margin in words.
- [ ] Man of the match card picks the right player and shows correct figures.
- [ ] Highlights reel shows the best 3 moments, 3 s each, skippable.
- [ ] Full scorecard lists all batsmen, all bowlers, and fall of wickets.
- [ ] REMATCH, NEXT MATCH and HOME all work from result and scorecard.
- [ ] Confetti, handshakes, losing captain walk-off and crowd chant all play.
- [ ] Trophy cutscene plays only on a 3rd straight win, and is skippable.

---

## 7. Presentation — cameras, replays, commentary, sound

### 7.1 Broadcast cameras (the match is watched, not just played)
- Main camera: behind the bowler's arm, high and slightly to the off side —
  the classic TV angle. This is the camera for every ball.
- Stump cam: low camera behind the stumps, used for 2 seconds on every appeal
  (LBW, caught behind, stumped) and on every bowled.
- High spidercam: top-down view from above the pitch, used for replays of
  sixes and run-outs, showing the whole ground.
- Close-up camera: on the batsman after a four or six, and on the bowler after
  a wicket — face, sweat, smile or frustration, 2 seconds.
- Camera cuts are instant (no fade longer than 0.2 seconds) and never happen
  while the ball is in play — only between balls.

### 7.2 Replay system (every big moment, again, in slow motion)
- Every wicket and every six is auto-replayed in slow motion (0.5x speed) for
  3 seconds, from the best camera angle, with a "REPLAY" tag in the corner.
- Run-outs and great catches are also replayed — the moment the bails fly or
  the ball lands in the hands, frame by frame.
- Every replay is skippable with one tap; the game never waits for a replay
  to finish before the next ball can be bowled.
- Replays never show a wrong angle: a six is shown from spidercam, a bowled
  from stump cam, a catch from the close-up.

### 7.3 Commentary text lines (bottom of the screen)
- One short line at the bottom after every notable event, shown for 2 seconds:
  "What a shot!", "That was close!", "Huge appeal — and the finger goes up!",
  "Fifty up for Rohit!", "What a catch!".
- The line matches the event exactly — never a random line, never a line for
  the wrong event (no "What a shot!" on a dot ball).
- Commentary lines are text only in this version — no voice commentary yet.
- The line never covers the batsman, the ball, or the RUN button.

### 7.4 Crowd audio layers (four layers, mixed live)
- Murmur: low crowd noise, always on, volume 30% — the base of every moment.
- Cheer: on every four or six, volume jumps to 100% for 3 seconds, then fades.
- Gasp: on a near miss (ball passing the bat, dropped catch, close LBW shout),
  a sharp intake of breath from the crowd for 1 second.
- Chanting: when the home team is winning or a batsman reaches fifty, the
  crowd chants the team name or the player's name for 5 seconds.
- The layers never clip or distort — maximum combined volume is capped at
  90% of the device's output.

### 7.5 Score bug design (team colours, always readable)
- Batting team's colour fills the bug's background; the bowling team's colour
  is the border. Green for the batting team in this game's default theme.
- Text is white on the coloured background, bold, readable at arm's length on
  a 6-inch phone screen.
- The bug pulses once (0.3 seconds) when the score changes — a small flash
  that says "look, something happened".

### 7.6 Small details — presentation must feel like TV (do not skip)
- Camera flashes from the crowd on big moments: 5–10 white flashes in the
  stands when a six is hit or a wicket falls.
- Spidercam wire shadow crosses the pitch once per over, slowly, for 2 seconds.
- Commentator excitement rises with the required rate — more exclamation
  marks and bigger words ("UNBELIEVABLE!") when 12+ runs are needed per over.
- Stump microphone "thock" on every ball — the sound of the ball hitting the
  bat or the pitch, picked up close, 0.1 seconds after contact.
- Day-to-dusk light change across the match: the sun lowers, shadows lengthen,
  floodlights grow brighter from the 1st over to the 5th — the same match,
  visibly later in the day.
- The broadcast score bug and the stadium scoreboard always agree (see
  Section 5).

### 7.7 Acceptance checks (how we know Section 7 is done right)
- [ ] Main, stump, spidercam and close-up cameras each appear at the right
  moments, never while the ball is in play.
- [ ] Every wicket and six auto-replays in slow motion for 3 s, skippable.
- [ ] Commentary lines match their events exactly, shown for 2 s.
- [ ] Crowd murmur, cheer, gasp and chanting all trigger at the right moments.
- [ ] Score bug is readable, team-coloured, and pulses on score changes.
- [ ] Camera flashes, wire shadow, stump-mic "thock" and light change all
  visible/audible in the phone video.

---

## 8. Budgets — performance rules (hard limits, not wishes)

### 8.1 Rendering budgets
- Total triangles in a match scene: under 180,000 — players, stadium, crowd,
  pitch, and props all together. If the scene is over budget, crowd detail is
  cut first, never the players or the pitch.
- Draw calls: 150 maximum per frame. Batch the crowd, batch the stands, batch
  the advertising boards — one material per batch.
- Shadows: one directional shadow map only (the sun). No per-player shadow
  maps, no real-time shadows on the crowd.
- Textures: no texture bigger than 2048x2048; the outfield grass texture is
  1024x1024 and tiles.

### 8.2 Frame rate (measured on the real phone, not in the editor)
- Target: 60 fps on the Samsung Galaxy A25 (SM-A253C) for the whole match.
- Hard floor: never below 55 fps, even in crowd shots with confetti falling.
- If fps drops below 55 for more than 2 seconds, the game drops crowd
  animation distance automatically (far stands freeze, near stands keep
  moving) and logs the drop.
- Frame rate is measured with the RGC_DEVICE fps counter and written into the
  review pack log — a claim of "60 fps" without the log means nothing.

### 8.3 Size and loading budgets
- APK size target: 120 MB maximum. If the build is bigger, textures are
  compressed first, audio second, models never.
- App open to stadium shot: 1 second maximum.
- PLAY tap to toss: 2 seconds maximum.
- Toss to first ball: 15 seconds total from app tap (see Section 1).
- No loading screen longer than 2 seconds anywhere in the game.

### 8.4 Battery and memory budgets
- One full T5 match (10–12 minutes): 8% battery drain maximum on the
  Galaxy A25, measured from 100% with the screen at 50% brightness.
- Memory: 1.2 GB maximum while playing. If memory passes 1.0 GB, crowd
  textures are unloaded from the far stands first.
- The game never runs in the background: when the player leaves the app, the
  match pauses and the frame rate drops to 0 within 1 second.

### 8.5 Device test rules (every milestone, no exceptions)
- EditMode tests pass (all of them — a single failure blocks the milestone).
- APK installs with `adb install -r` directly on the Galaxy A25 — no sideload
  tricks, no emulator-only proof.
- The review pack contains: TEST-REPORT.md, phone screenshots, adb
  screenrecord video of a full match, logcat, and the fps log.
- The review pack is checked against THIS design, section by section, with
  the acceptance checklists (Sections 1.6, 2.10, 3.8, 4.8, 5.8, 6.7, 7.7,
  8.6) ticked off one by one. An unchecked box is not "done".

### 8.6 Acceptance checks (how we know Section 8 is done right)
- [ ] Total triangles counted in the log: under 180,000.
- [ ] Draw calls counted in the log: 150 or fewer.
- [ ] Fps log shows 60 fps, never below 55, on the Galaxy A25.
- [ ] APK weighed: 120 MB or less.
- [ ] Loading times measured: open ≤ 1 s, PLAY to toss ≤ 2 s, first ball ≤ 15 s.
- [ ] Battery drain for one full match: 8% or less.
- [ ] Memory while playing: 1.2 GB or less.
- [ ] Review pack contains tests, APK install proof, screenshots, video,
  logcat and fps log — all checked against this design.


Status: ALL SECTIONS PUBLISHED (1-8). Design complete — ready for the Codex build prompt.
