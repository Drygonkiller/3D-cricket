using System;
using UnityEngine;
using RealGroundCricket.MatchLogic;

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
        private static readonly string[] Metro = { "N. Vale", "E. Shaw", "J. Marlow", "A. Suri", "L. Finch", "R. Dune", "K. North", "M. Wood", "D. Carr", "T. Hale", "P. Wells" };
        private static readonly string[] Coastal = { "D. Reed", "V. Lake", "S. Stone", "C. Hart", "T. Marsh", "G. West", "P. Brook", "I. Farrow", "W. Birch", "F. Wren", "B. Cove" };
        private GUIStyle large, headline, body, small, button;
        private Texture2D pixel;

        private void OnGUI()
        {
            if (ball == null) return;
            InitStyles();
            Rect safe = Screen.safeArea;
            float ratio = Mathf.Min(safe.width / 960, safe.height / 540);
            if (ratio <= 0) return;
            float w = safe.width / ratio, h = safe.height / ratio;
            GUI.matrix = Matrix4x4.TRS(new Vector3(safe.x,Screen.height - safe.yMax,0), Quaternion.identity, Vector3.one * ratio);
            switch (phase)
            {
                case Phase.Toss: ShowToss(w,h); break;
                case Phase.Summary: ShowSummary(w,h); break;
                case Phase.Result: ShowResult(w,h); break;
                default: ShowScore(w,h); break;
            }
        }

        private void InitStyles()
        {
            if (pixel) return;
            pixel = Texture2D.whiteTexture;
            large = Font(37, FontStyle.Bold); headline = Font(24, FontStyle.Bold);
            body = Font(18, FontStyle.Normal); small = Font(14, FontStyle.Bold);
            button = new GUIStyle(GUI.skin.button) { fontSize = 19, fontStyle = FontStyle.Bold };
        }

        private static GUIStyle Font(int size, FontStyle weight)
        {
            return new GUIStyle(GUI.skin.label) { fontSize = size, fontStyle = weight, clipping = TextClipping.Clip,
                padding = new RectOffset(0,0,0,0), alignment = TextAnchor.MiddleLeft };
        }

        private void ShowToss(float w,float h)
        {
            float y = (h-386) * .5f;
            Panel(new Rect(24,y,502,386));
            Text(46,y+26,440,24,"METRO XI   /   COASTAL XI",small,Mint);
            Text(46,y+56,452,57,"Real Ground Cricket 3D",large,Ice);
            Text(46,y+115,420,35,"5-over chase",headline,Ice);
            Text(46,y+155,435,32,"Call the toss to start the match.",body,Dull);
            if (GUI.Button(new Rect(46,y+205,204,52),"Heads",button)) StartMatch(false);
            if (GUI.Button(new Rect(265,y+205,204,52),"Tails",button)) StartMatch(false,false);
            Fill(new Rect(46,y+278,422,1),Line);
            if (GUI.Button(new Rect(46,y+304,146,47),"Nets",button)) StartMatch(true);
            Text(206,y+309,285,40,"Practise swipe batting",body,Dull);
        }

        private void ShowSummary(float w,float h)
        {
            float x = (w-600)*.5f, y = (h-337)*.5f;
            Panel(new Rect(x,y,600,337));
            Text(x+25,y+23,550,26,toss,body,Dull);
            Text(x+25,y+62,550,49,$"Coastal XI   {match.Opposition.Runs}/{match.Opposition.Wickets}   ({match.Opposition.Overs})",headline,Ice);
            Text(x+25,y+118,550,46,$"Target  {match.Player.Target}",large,Mint);
            var records = match.Opposition.Records;
            int shown = Mathf.Min(records.Count, 12);
            for (int i = 0; i < shown; i++)
            {
                var ball = records[records.Count-shown+i].Score;
                float start = x + 25 + i*45;
                Fill(new Rect(start,y+181,40,30),Line);
                Text(start+6,y+181,34,30,BallLabel(ball),small,Ice);
            }
            if (GUI.Button(new Rect(x+25,y+250,219,55),"Start the chase",button)) NextBall();
        }

        private void ShowScore(float w,float h)
        {
            var innings = match.Player;
            const float x = 18;
            float y = h - (innings.Nets ? 137 : 157);
            Panel(new Rect(x,y,438,innings.Nets ? 119 : 139));
            Text(x+15,y+8,226,22,innings.Nets ? "NETS    /    METRO XI" : "METRO XI   /   CHASE",small,Mint);
            Text(x+15,y+30,160,54,$"{innings.Runs}/{innings.Wickets}",large,Ice);
            Text(x+179,y+44,128,35,$"{innings.Overs} OV",headline,Ice);
            if (speed > 0) Text(x+303,y+45,125,35,$"{speed:F0} kph",headline,Amber);
            Text(x+15,y+83,412,21,$"{Metro[innings.Striker]}* {innings.BattingRuns[innings.Striker]}     {Metro[innings.NonStriker]} {innings.BattingRuns[innings.NonStriker]}",body,Dull);
            if (!innings.Nets) Text(x+15,y+107,410,22,$"Target {innings.Target}     Need {innings.Needed} from {innings.BallsLeft}",body,Ice);
            if (innings.Nets)
            {
                Panel(new Rect(w-448,18,430,78));
                Text(w-432,24,400,22,"Swipe down to defend   /   Up to loft",small,Ice);
                Text(w-432,51,280,25,"Angle aims   /   Speed adds power",small,Dull);
                if (GUI.Button(new Rect(w-131,52,94,32),"Exit",button)) Stage(Phase.Toss);
            }
            if (phase == Phase.Pitch) TimingMeter(w,h);
            if (phase == Phase.Replay || phase == Phase.Signal)
            {
                float cx = (w-316)*.5f;
                Panel(new Rect(cx,24,316,77));
                Text(cx+16,30,284,35,announcement,headline,Amber);
                if (phase == Phase.Replay) Text(cx+16,66,284,22,"SLOW-MOTION REPLAY",small,Ice);
            }
            else if (innings.FreeHit) Text(w-138,22,118,31,"FREE HIT",headline,Amber);
        }

        private void TimingMeter(float w, float h)
        {
            const float size = 238;
            float x = w - size - 25, y = h - 52;
            float good = size * Normal.GoodMs / (Normal.ContactMs * 2);
            float perfect = size * Normal.PerfectMs / (Normal.ContactMs * 2);
            Fill(new Rect(x-8,y-7,size+16,42),Ink);
            Fill(new Rect(x,y,size,12),Line);
            Fill(new Rect(x+size/2-good,y,good*2,12),Amber);
            Fill(new Rect(x+size/2-perfect,y,perfect*2,12),Mint);
            float offset = (timer*PitchRate-flight.ContactSeconds)*1000;
            float marker = x + size * Mathf.Clamp01((offset + Normal.ContactMs) / (2*Normal.ContactMs));
            Fill(new Rect(marker-2,y-3,4,18),Ice);
            Text(x,y+12,size,19,"SWIPE AT THE CREASE",small,Ice);
        }

        private void ShowResult(float w,float h)
        {
            float x = (w-841)*.5f, y = (h-446)*.5f;
            var a = match.Player; var b = match.Opposition;
            int p = a.TopBatter(), o = b.TopBatter();
            string name = a.BattingRuns[p] >= b.BattingRuns[o] ? Metro[p] : Coastal[o];
            int runs = Mathf.Max(a.BattingRuns[p],b.BattingRuns[o]);
            string result = a.Result == MatchResult.Win ? "Metro XI win" : a.Result == MatchResult.Tie ? "Match tied" : "Coastal XI win";
            Panel(new Rect(x,y,841,446));
            Text(x+23,y+15,790,49,result,large,Mint);
            Text(x+23,y+68,775,29,$"Metro XI  {a.Runs}/{a.Wickets} ({a.Overs})     Coastal XI  {b.Runs}/{b.Wickets} ({b.Overs})",headline,Ice);
            Text(x+23,y+108,775,28,$"Player of the match   {name}   /   {runs} runs",body,Amber);
            ChartWheel(new Rect(x+23,y+153,362,216));
            ChartOvers(new Rect(x+402,y+153,413,216));
            if (GUI.Button(new Rect(x+23,y+387,199,43),"Back to toss",button)) Stage(Phase.Toss);
        }

        private void ChartWheel(Rect rect)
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
            foreach (var rec in match.Player.Records)
            {
                if (rec.Score.BatRuns == 0) continue;
                float angle = rec.Direction*Mathf.Deg2Rad;
                float meters = rec.Score.Boundary > 0 ? radius : radius*(.29f+rec.Score.BatRuns*.13f);
                Segment(center,center+new Vector2(Mathf.Sin(angle),Mathf.Cos(angle))*meters,rec.Score.Boundary == 6 ? Amber : Mint,2);
            }
            Fill(new Rect(center.x-2,center.y-5,4,10),Ice);
        }

        private void ChartOvers(Rect rect)
        {
            Fill(rect,Line);
            Text(rect.x+12,rect.y+6,rect.width-24,26,"Runs by over",small,Ice);
            var overs = match.Player.OverRuns;
            int largest = 5;
            foreach (int runs in overs) largest = Mathf.Max(largest,runs);
            for (int i = 0; i < overs.Count; i++)
            {
                float x = rect.x + 28 + i*75, baseY = rect.yMax-27;
                float bar = overs[i]*128f/largest;
                Fill(new Rect(x,baseY-bar,44,bar),Mint);
                Text(x,baseY-bar-23,45,22,overs[i].ToString(),small,Ice);
                Text(x+15,baseY+1,45,22,(i+1).ToString(),small,Dull);
            }
        }

        private static string BallLabel(ScoreBall ball) => ball.Wicket != Dismissal.None ? "W" :
            ball.Extra == Extra.Wide ? "Wd" : ball.Extra == Extra.NoBall ? "Nb" : ball.BatRuns.ToString();

        private void Panel(Rect rect) { Fill(rect,Ink); Fill(new Rect(rect.x,rect.y,rect.width,2),Mint); }
        private void Text(float x,float y,float w,float h,string value,GUIStyle style,Color color)
        { style.normal.textColor = color; GUI.Label(new Rect(x,y,w,h),value,style); }
        private void Fill(Rect r,Color c) { var old = GUI.color; GUI.color = c; GUI.DrawTexture(r,pixel); GUI.color = old; }
        private void Segment(Vector2 start,Vector2 end,Color color,float thickness)
        {
            Matrix4x4 old = GUI.matrix;
            var delta = end-start;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg,start);
            Fill(new Rect(start.x,start.y-thickness*.5f,delta.magnitude,thickness),color);
            GUI.matrix = old;
        }
    }
}
