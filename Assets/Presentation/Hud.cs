using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using RealGroundCricket.MatchLogic;
using HudText = UnityEngine.UI.Text;

namespace RealGroundCricket.Presentation
{
    public sealed partial class Broadcast
    {
        private static readonly Color Ink = new Color(.028f,.064f,.085f,.96f);
        private static readonly Color Line = new Color(.13f,.24f,.28f);
        private static readonly Color Ice = new Color(.87f,.94f,.93f);
        private static readonly Color Mint = new Color(.43f,.94f,.71f);
        private static readonly Color Amber = new Color(1,.76f,.39f);
        private static readonly Color Dull = new Color(.61f,.73f,.74f);
        private static readonly string[] Metro = { "N. Vale", "E. Shaw", "J. Marlow", "A. Suri", "L. Finch", "F. Lorne", "K. North", "M. Wood", "D. Carr", "T. Hale", "P. Wells" };
        private static readonly string[] Coastal = { "D. Reed", "V. Lake", "S. Stone", "C. Hart", "T. Marsh", "G. West", "P. Brook", "I. Farrow", "W. Birch", "F. Wren", "B. Cove" };
        private static readonly (int Size, FontStyle Weight) large = (37, FontStyle.Bold), headline = (24, FontStyle.Bold),
            body = (18, FontStyle.Normal), small = (14, FontStyle.Bold);
        private readonly List<HudText> hudLabels = new List<HudText>();
        private readonly List<Image> hudFills = new List<Image>();
        private readonly List<Button> hudButtons = new List<Button>();
        private int usedLabels, usedFills, usedButtons;
        public Canvas hudCanvas;
        private RectTransform hudRoot, timingCursor;
        private Image scorePulse;
        private Font hudFont;
        private Rect hudSafeArea;
        private Vector2Int hudScreen;
        private float timingStart;
        private bool hudDirty = true;

        private void RefreshHud()
        {
            Rect safe = Screen.safeArea;
            var screen = new Vector2Int(Screen.width, Screen.height);
            if (hudDirty || safe != hudSafeArea || screen != hudScreen)
            {
                float ratio = Mathf.Min(safe.width / 960, safe.height / 540);
                if (ratio <= 0 || screen.x <= 0 || screen.y <= 0) return;
                if (!hudRoot) InitializeHud();
                hudCanvas.scaleFactor = ratio;
                hudRoot.anchorMin = new Vector2(safe.xMin / screen.x, safe.yMin / screen.y);
                hudRoot.anchorMax = new Vector2(safe.xMax / screen.x, safe.yMax / screen.y);
                hudRoot.offsetMin = hudRoot.offsetMax = Vector2.zero;
                hudSafeArea = safe;
                hudScreen = screen;
                hudDirty = false;
                usedLabels = usedFills = usedButtons = 0;
                timingCursor = null;
                scorePulse = null;
                aimMarker = null;
                if (paceSlider) paceSlider.gameObject.SetActive(false);
                float w = safe.width / ratio, h = safe.height / ratio;
                switch (phase)
                {
                    case Phase.Toss: ShowToss(w,h); break;
                    case Phase.OpeningPan: case Phase.OpeningCard: case Phase.OpeningToss:
                    case Phase.Lineups: case Phase.WalkOut: case Phase.Hush: ShowOpening(w,h); break;
                    case Phase.TossChoice: ShowTossChoice(w,h); break;
                    case Phase.Summary: ShowSummary(w,h); break;
                    case Phase.OverSelect: ShowOverSelection(w,h); break;
                    case Phase.Aim: ShowAim(w,h); break;
                    case Phase.Result: ShowResult(w,h); break;
                    default: ShowScore(w,h); break;
                }
                HideUnused(hudLabels, usedLabels);
                HideUnused(hudFills, usedFills);
                HideUnused(hudButtons, usedButtons);
            }

            if (timingCursor)
            {
                float progress = phase == Phase.RunUp
                    ? Mathf.Clamp01(timer / (RunUp + ReleaseTail))
                    : Mathf.Clamp01((TimingError(Time.unscaledTimeAsDouble,contactAt) + Normal.ContactMs) / (2f * Normal.ContactMs));
                var position = timingCursor.anchoredPosition;
                position.x = timingStart + TimingWidth * progress - 2;
                timingCursor.anchoredPosition = position;
            }
            if (aimMarker) MoveAimMarker();
            if (scorePulse) scorePulse.color = new Color(Mint.r,Mint.g,Mint.b,.38f * Mathf.Exp(-4*timer));
        }

        private void InitializeHud()
        {
            if (!hudCanvas) throw new InvalidOperationException("Generate the stadium scene with its broadcast HUD before playing.");
            hudRoot = new GameObject("Safe area", typeof(RectTransform)).GetComponent<RectTransform>();
            hudRoot.SetParent(hudCanvas.transform, false);
            hudFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private void ShowToss(float w,float h)
        {
            float y = (h-386) * .5f;
            Panel(new Rect(24,y,502,405));
            Text(46,y+26,440,24,"METRO XI   /   COASTAL XI",small,Mint);
            Text(46,y+56,452,57,"Real Ground Cricket 3D",large,Ice);
            AddButton(new Rect(46,y+119,204,43),chosenOvers == 5 ? "T5 selected" : "T5",() => ChooseOvers(5));
            AddButton(new Rect(265,y+119,204,43),chosenOvers == 10 ? "T10 selected" : "T10",() => ChooseOvers(10));
            Text(46,y+175,435,32,"At the ground, call the toss to decide who bats.",body,Dull);
            AddButton(new Rect(46,y+219,204,52),"Start match",StartOpening);
            AddButton(new Rect(265,y+219,204,52),sound.Muted ? "Sound off" : "Sound on",
                () => { sound.ToggleMute(); hudDirty = true; });
            Fill(new Rect(46,y+293,422,1),Line);
            AddButton(new Rect(46,y+320,146,47),"Nets",() => StartMatch(true));
            Text(206,y+325,285,40,"Practise swipe batting",body,Dull);
        }

        private void ChooseOvers(int overs) { chosenOvers = overs; hudDirty = true; }

        private void ShowOpening(float w,float h)
        {
            float x = (w-594)*.5f;
            if (!openingSkipped && phase != Phase.OpeningToss)
                AddButton(new Rect(w-151,22,127,45),"Skip opening",SkipOpening);
            if (phase == Phase.OpeningPan) return;
            if (phase == Phase.OpeningCard)
            {
                Panel(new Rect(x,h*.30f,594,167));
                Text(x+24,h*.30f+28,530,28,$"T{chosenOvers}   /   REAL GROUND STADIUM",small,Mint);
                Text(x+24,h*.30f+75,530,54,"METRO XI  v  COASTAL XI",large,Ice);
            }
            else if (phase == Phase.OpeningToss)
            {
                Panel(new Rect(x,h-177,594,151));
                Text(x+24,h-169,530,44,"The toss",headline,Ice);
                AddButton(new Rect(x+24,h-104,251,49),"Heads",() => StartMatch(false));
                AddButton(new Rect(x+300,h-104,251,49),"Tails",() => StartMatch(false,false));
            }
            else if (phase == Phase.Lineups)
            {
                x = (w-676)*.5f;
                Panel(new Rect(x,34,676,446));
                Text(x+24,48,305,42,"METRO XI",headline,Mint);
                Text(x+351,48,305,42,"COASTAL XI",headline,Amber);
                for (int i = 0; i < Metro.Length; i++)
                {
                    Text(x+24,102+i*31,305,26,$"{i+1:00}  {Metro[i]}",body,Ice);
                    Text(x+351,102+i*31,305,26,$"{i+1:00}  {Coastal[i]}",body,Ice);
                }
            }
            else if (phase == Phase.WalkOut)
                Text(46,h-91,605,55,match.IsBowling ? "Coastal XI openers walk out" : "Metro XI openers walk out",large,Ice);
            else Text(46,h-91,605,55,"Ready for the first ball",headline,Ice);
        }

        private void ShowTossChoice(float w,float h)
        {
            float x = (w-474)*.5f, y = (h-216)*.5f;
            Panel(new Rect(x,y,474,216));
            Text(x+22,y+26,430,50,toss,headline,Mint);
            Text(x+22,y+82,430,29,$"Choose who bats first in this T{chosenOvers}.",body,Ice);
            AddButton(new Rect(x+22,y+137,205,54),"Bat first",() => BeginFullMatch(true));
            AddButton(new Rect(x+246,y+137,205,54),"Bowl first",() => BeginFullMatch(false));
        }

        private void ShowSummary(float w,float h)
        {
            float x = (w-600)*.5f, y = (h-337)*.5f;
            Panel(new Rect(x,y,600,337));
            bool interval = match.BetweenInnings;
            var innings = match.Active;
            string team = match.IsBowling ? "Coastal XI" : "Metro XI";
            Text(x+25,y+23,550,26,interval ? "INNINGS BREAK" : toss,body,Dull);
            Text(x+25,y+62,550,49,interval ? $"{team}   {innings.Runs}/{innings.Wickets}   ({innings.Overs})" : $"{team} bats first",headline,Ice);
            Text(x+25,y+118,550,46,interval ? $"Target  {match.ChaseTarget}" : $"T{match.Overs} match",large,Mint);
            var records = innings.Records;
            int shown = Mathf.Min(records.Count, 12);
            for (int i = 0; i < shown; i++)
            {
                var ball = records[records.Count-shown+i].Score;
                float start = x + 25 + i*45;
                Fill(new Rect(start,y+181,40,30),Line);
                Text(start+6,y+181,34,30,BallLabel(ball),small,Ice);
            }
            AddButton(new Rect(x+25,y+250,219,55),interval ? "Start second innings" : "Start first innings",BeginInnings);
            if (!interval) AddButton(new Rect(x+265,y+250,180,55),"Back to toss",() => Stage(Phase.Toss));
        }

        private void ShowScore(float w,float h)
        {
            var innings = match.Active;
            bool bowling = match.IsBowling;
            var names = bowling ? Coastal : Metro;
            const float x = 18;
            float y = h - (innings.Nets ? 137 : 157);
            Panel(new Rect(x,y,438,innings.Nets ? 119 : 139));
            Text(x+15,y+8,360,22,innings.Nets ? "NETS    /    METRO XI" : bowling ? "COASTAL XI   /   BOWLING" : "METRO XI   /   BATTING",small,Mint);
            Text(x+15,y+30,160,54,$"{innings.Runs}/{innings.Wickets}",large,Ice);
            Text(x+179,y+44,128,35,$"{innings.Overs} OV",headline,Ice);
            if (speed > 0) Text(x+303,y+45,125,35,$"{speed:F0} kph",headline,Amber);
            Text(x+15,y+83,412,21,$"{names[innings.Striker]}* {innings.BattingRuns[innings.Striker]}     {names[innings.NonStriker]} {innings.BattingRuns[innings.NonStriker]}",body,Dull);
            if (!innings.Nets) Text(x+15,y+107,410,22,innings.Target == 0 ? $"First innings   /   {innings.BallsLeft} balls left" :
                $"Target {innings.Target}     Need {innings.Needed} from {innings.BallsLeft}",body,Ice);
            if (innings.Nets)
            {
                Panel(new Rect(w-448,18,430,78));
                Text(w-432,24,400,22,"Swipe down to defend   /   Up to loft",small,Ice);
                Text(w-432,51,280,25,"Angle aims   /   Speed adds power",small,Dull);
                AddButton(new Rect(w-131,52,94,32),"Exit",() => Stage(Phase.Toss));
            }
            if (phase == Phase.Pitch && !bowling) TimingMeter(w,h);
            if (phase == Phase.RunUp && bowling) ShowReleaseMeter(w,h);
            if (phase == Phase.Pitch && bowling)
                Text(w-268,h-57,246,35,patternRead ? "BATTER READ THE PATTERN" : ReleaseLabel(PlayerBowling.Grade(releaseError.Value)),small,Amber);
            if (phase == Phase.Signal)
            {
                float cx = (w-316)*.5f;
                Panel(new Rect(cx,24,316,77));
                Text(cx+16,30,284,35,announcement,headline,Amber);
                var grade = outcome.Stroke.Timing;
                string label = grade == Timing.Miss ? "TOO LATE" : grade.ToString().ToUpperInvariant();
                Color color = grade == Timing.Perfect ? Mint : grade == Timing.Good ? Ice :
                    grade == Timing.Miss ? new Color(1,.43f,.43f) : Amber;
                Text(cx+16,66,284,22,$"{label}    /    BALL {innings.Records.Count}",small,color);
                if (outcome.Score.BatRuns == 0 && outcome.Score.Extra == Extra.None && outcome.Score.Wicket == Dismissal.None)
                    scorePulse = Fill(new Rect(x,y,438,3),Mint).GetComponent<Image>();
            }
            else if (innings.FreeHit) Text(w-138,22,118,31,"FREE HIT",headline,Amber);
        }

        private const float TimingWidth = 238;

        private void TimingMeter(float w, float h)
        {
            const float size = TimingWidth;
            float x = w - size - 25, y = h - 52;
            float good = size * Normal.GoodMs / (Normal.ContactMs * 2);
            float perfect = size * Normal.PerfectMs / (Normal.ContactMs * 2);
            Fill(new Rect(x-8,y-7,size+16,42),Ink);
            Fill(new Rect(x,y,size,12),Line);
            Fill(new Rect(x+size/2-good,y,good*2,12),Amber);
            Fill(new Rect(x+size/2-perfect,y,perfect*2,12),Mint);
            timingStart = x;
            timingCursor = Fill(new Rect(x,y-3,4,18),Ice);
            Text(x,y+12,size,19,"SWIPE AT THE CREASE",small,Ice);
        }

        private void ShowResult(float w,float h)
        {
            float x = (w-841)*.5f, y = (h-446)*.5f;
            var a = match.Player; var b = match.Opposition;
            int p = a.TopBatter(), o = b.TopBatter();
            string name = a.BattingRuns[p] >= b.BattingRuns[o] ? Metro[p] : Coastal[o];
            int runs = Mathf.Max(a.BattingRuns[p],b.BattingRuns[o]);
            string result = match.Result == MatchResult.Win ? "Metro XI win" : match.Result == MatchResult.Tie ? "Match tied" : "Coastal XI win";
            Panel(new Rect(x,y,841,446));
            Text(x+23,y+15,790,49,result,large,Mint);
            Text(x+23,y+68,775,29,$"Metro XI  {a.Runs}/{a.Wickets} ({a.Overs})     Coastal XI  {b.Runs}/{b.Wickets} ({b.Overs})",headline,Ice);
            Text(x+23,y+108,775,28,$"Player of the match   {name}   /   {runs} runs",body,Amber);
            var chart = chartOpposition ? b : a;
            ChartWheel(new Rect(x+23,y+153,362,216),chart);
            ChartOvers(new Rect(x+402,y+153,413,216),chart);
            AddButton(new Rect(x+23,y+387,199,43),"Back to toss",() => Stage(Phase.Toss));
            AddButton(new Rect(x+238,y+387,285,43),chartOpposition ? "Charts / Coastal XI" : "Charts / Metro XI",
                () => { chartOpposition = !chartOpposition; hudDirty = true; });
        }

        private void ChartWheel(Rect rect,Innings innings)
        {
            Fill(rect,Line);
            Text(rect.x+12,rect.y+6,rect.width-24,26,"Wagon wheel",small,Ice);
            Vector2 center = new Vector2(rect.center.x,rect.y+127);
            const float radius = 73;
            for (int i = 0; i < 24; i++)
            {
                float a = i*Mathf.PI/12, b = (i+1)*Mathf.PI/12;
                Segment(center+new Vector2(Mathf.Sin(a),Mathf.Cos(a))*radius,center+new Vector2(Mathf.Sin(b),Mathf.Cos(b))*radius,Dull,1);
            }
            foreach (var rec in innings.Records)
            {
                if (rec.Score.BatRuns == 0) continue;
                float angle = rec.Direction*Mathf.Deg2Rad;
                float meters = rec.Score.Boundary > 0 ? radius : radius*(.29f+rec.Score.BatRuns*.13f);
                Segment(center,center+new Vector2(Mathf.Sin(angle),Mathf.Cos(angle))*meters,rec.Score.Boundary == 6 ? Amber : Mint,2);
            }
            Fill(new Rect(center.x-2,center.y-5,4,10),Ice);
        }

        private void ChartOvers(Rect rect,Innings innings)
        {
            Fill(rect,Line);
            Text(rect.x+12,rect.y+6,rect.width-24,26,"Runs by over",small,Ice);
            var overs = innings.OverRuns;
            float spacing = (rect.width - 34) / overs.Count;
            float barWidth = Mathf.Min(44,spacing - 10);
            int largest = 5;
            foreach (int runs in overs) largest = Mathf.Max(largest,runs);
            for (int i = 0; i < overs.Count; i++)
            {
                float x = rect.x + 21 + i*spacing, baseY = rect.yMax-27;
                float bar = overs[i]*128f/largest;
                Fill(new Rect(x,baseY-bar,barWidth,bar),Mint);
                Text(x,baseY-bar-23,spacing,22,overs[i].ToString(),small,Ice);
                Text(x,baseY+1,spacing,22,(i+1).ToString(),small,Dull);
            }
        }

        private static string BallLabel(ScoreBall ball) => ball.Wicket != Dismissal.None ? "W" :
            ball.Extra == Extra.Wide ? "Wd" : ball.Extra == Extra.NoBall ? "Nb" : ball.BatRuns.ToString();

        private void Panel(Rect rect) { Fill(rect,Ink); Fill(new Rect(rect.x,rect.y,rect.width,2),Mint); }
        private void Text(float x,float y,float w,float h,string value,(int Size, FontStyle Weight) style,Color color)
        {
            var label = Take(hudLabels, ref usedLabels, "HUD label");
            Place(label.rectTransform, new Rect(x,y,w,h));
            SetLabel(label, value, style.Size, style.Weight, color, TextAnchor.MiddleLeft);
        }

        private RectTransform Fill(Rect rect,Color color)
        {
            var image = Take(hudFills, ref usedFills, "HUD fill");
            image.raycastTarget = false;
            image.color = color;
            Place(image.rectTransform, rect);
            return image.rectTransform;
        }

        private void AddButton(Rect rect,string caption,UnityAction action)
        {
            var control = Take(hudButtons, ref usedButtons, "HUD button");
            var layout = (RectTransform)control.transform;
            Place(layout, rect);
            if (!control.targetGraphic)
            {
                var background = control.gameObject.AddComponent<Image>();
                background.color = Line;
                control.targetGraphic = background;
                var labelRect = new GameObject("Caption", typeof(RectTransform), typeof(HudText)).GetComponent<RectTransform>();
                labelRect.SetParent(layout, false);
                labelRect.anchorMin = Vector2.zero;
                labelRect.anchorMax = Vector2.one;
                labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
            }
            SetLabel(control.GetComponentInChildren<HudText>(), caption, 19, FontStyle.Bold, Ice, TextAnchor.MiddleCenter);
            control.onClick.RemoveAllListeners();
            control.onClick.AddListener(action);
        }

        private void SetLabel(HudText label,string value,int size,FontStyle weight,Color color,TextAnchor alignment)
        {
            label.font = hudFont;
            label.fontSize = size;
            label.fontStyle = weight;
            label.color = color;
            label.alignment = alignment;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.supportRichText = false;
            label.raycastTarget = false;
            label.text = value;
        }

        private T Take<T>(List<T> controls,ref int used,string name) where T : Component
        {
            if (used == controls.Count)
            {
                var control = new GameObject(name, typeof(RectTransform), typeof(T)).GetComponent<T>();
                control.transform.SetParent(hudRoot, false);
                controls.Add(control);
            }
            var next = controls[used++];
            next.transform.SetAsLastSibling();
            next.gameObject.SetActive(true);
            return next;
        }

        private static void HideUnused<T>(List<T> controls,int used) where T : Component
        {
            for (int i = used; i < controls.Count; i++) controls[i].gameObject.SetActive(false);
        }

        private static void Place(RectTransform transform,Rect rect)
        {
            transform.anchorMin = transform.anchorMax = transform.pivot = new Vector2(0,1);
            transform.anchoredPosition = new Vector2(rect.x,-rect.y);
            transform.sizeDelta = rect.size;
            transform.localRotation = Quaternion.identity;
        }

        private void Segment(Vector2 start,Vector2 end,Color color,float thickness)
        {
            var delta = end-start;
            var segment = Fill(new Rect(start.x,start.y,delta.magnitude,thickness),color);
            segment.pivot = new Vector2(0,.5f);
            segment.localRotation = Quaternion.Euler(0,0,-Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg);
        }
    }
}
