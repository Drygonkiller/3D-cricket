using RealGroundCricket.MatchLogic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RealGroundCricket.Presentation
{
    public sealed partial class Broadcast
    {
        private const float ReleaseTail = .24f;
        private static readonly DeliveryType[] deliveryTypes =
        {
            DeliveryType.Pace, DeliveryType.Inswing, DeliveryType.Outswing, DeliveryType.LegSpin,
            DeliveryType.OffSpin, DeliveryType.Slower, DeliveryType.Yorker
        };
        private static readonly string[] typeLabels = { "Pace", "In swing", "Out swing", "Leg spin", "Off spin", "Slower", "Yorker" };
        private static readonly string[] fieldNames = { "Powerplay", "Middle overs", "Death" };
        private BowlingAim aim = new BowlingAim(DeliveryType.Pace,-.25f,3f,132);
        private int chosenOvers = 5, aimFinger = -1;
        private int? releaseError;
        private bool patternRead, chartOpposition;
        private FieldPreset selectedField;
        private Slider paceSlider;
        private Text paceLabel;
        private RectTransform aimMarker;
        private Material metroKit, coastalKit;

        private void ShowOverSelection(float w,float h)
        {
            float x = (w-552)*.5f, y = (h-360)*.5f;
            Panel(new Rect(x,y,552,360));
            Text(x+21,y+12,506,49,$"Choose bowler   /   Over {match.Active.Balls / 6 + 1}",headline,Ice);
            for (int i = 0; i < PlayerBowling.Bowlers.Count; i++)
            {
                int bowler = i;
                var player = PlayerBowling.Bowlers[i];
                string label = $"{player.Name}   •   {player.Control:P0} control   •   {match.OversBowled(i)}/{match.BowlerLimit}";
                var row = new Rect(x+21,y+63+i*42,510,36);
                if (match.CanBowl(i))
                    AddButton(row,label,() => { match.SelectOver(bowler, selectedField); Stage(Phase.Aim); });
                else Text(row.x+12,row.y,row.width-12,row.height,label + " overs",body,Dull);
            }
            Text(x+21,y+278,510,23,"FIELD SETTING FOR THIS OVER",small,Mint);
            for (int i = 0; i < fieldNames.Length; i++)
            {
                var option = (FieldPreset)i;
                AddButton(new Rect(x+21+i*172,y+303,165,38),fieldNames[i] + (selectedField == option ? " ✓" : ""),
                    () => { selectedField = option; hudDirty = true; });
            }
        }

        private void ShowAim(float w,float h)
        {
            var innings = match.Active;
            Panel(new Rect(20,18,300,384));
            Text(35,28,270,33,$"{PlayerBowling.Bowlers[match.BowlerIndex].Name} to bowl",headline,Ice);
            Text(35,64,270,26,$"{innings.Runs}/{innings.Wickets}  •  {innings.Overs} ov  •  {fieldNames[(int)match.Field]}",small,Dull);
            Text(35,96,270,25,"DRAG THE MARKER ON THE PITCH",small,Mint);
            for (int i = 0; i < deliveryTypes.Length; i++)
            {
                var type = deliveryTypes[i];
                AddButton(new Rect(35+(i%2)*138,131+(i/2)*37,129,32), typeLabels[i] + (type == aim.Type ? " ✓" : ""),
                    () => { aim = new BowlingAim(type,aim.X,aim.Z,DefaultSpeed(type)); hudDirty = true; });
            }
            Text(35,285,270,22,$"SPEED   {aim.Kph:F0} kph",small,Ice);
            paceLabel = hudLabels[usedLabels-1];
            PlaceSpeedSlider(new Rect(35,316,267,22));
            AddButton(new Rect(w-210,h-68,190,48),"Start run-up",() => Stage(Phase.WalkBack));
            aimMarker = Fill(new Rect(0,0,18,4),Mint);
            aimMarker.pivot = new Vector2(.5f,.5f);
        }

        private static float DefaultSpeed(DeliveryType type) =>
            PlayerBowling.IsSpin(type) ? 82 : type == DeliveryType.Slower ? 105 : 132;

        private void PlaceSpeedSlider(Rect rect)
        {
            if (!paceSlider)
            {
                var root = new GameObject("Bowling speed", typeof(RectTransform), typeof(Image), typeof(Slider));
                root.transform.SetParent(hudRoot, false);
                root.GetComponent<Image>().color = Line;
                paceSlider = root.GetComponent<Slider>();
                paceSlider.navigation = new Navigation { mode = Navigation.Mode.None };
                var handle = new GameObject("Speed indicator", typeof(RectTransform), typeof(Image));
                handle.transform.SetParent(root.transform, false);
                var image = handle.GetComponent<Image>();
                image.color = Mint;
                image.rectTransform.sizeDelta = new Vector2(12,22);
                paceSlider.handleRect = image.rectTransform;
                paceSlider.targetGraphic = image;
                paceSlider.wholeNumbers = true;
                paceSlider.onValueChanged.AddListener(SetPace);
            }
            var layout = (RectTransform)paceSlider.transform;
            Place(layout,rect);
            layout.SetAsLastSibling();
            bool spin = PlayerBowling.IsSpin(aim.Type);
            bool slow = aim.Type == DeliveryType.Slower;
            paceSlider.onValueChanged.RemoveListener(SetPace);
            paceSlider.minValue = spin ? 70 : slow ? 95 : 115;
            paceSlider.maxValue = spin ? 95 : slow ? 114 : 150;
            paceSlider.SetValueWithoutNotify(aim.Kph);
            paceSlider.onValueChanged.AddListener(SetPace);
            paceSlider.gameObject.SetActive(true);
        }

        private void SetPace(float value)
        {
            aim = new BowlingAim(aim.Type, aim.X, aim.Z, value);
            paceLabel.text = $"SPEED   {aim.Kph:F0} kph";
        }

        private void MoveAimMarker()
        {
            var position = television.WorldToScreenPoint(new Vector3(aim.X, .035f, aim.Z));
            aimMarker.anchoredPosition = new Vector2(position.x-hudSafeArea.xMin,position.y-hudSafeArea.yMax) / hudCanvas.scaleFactor;
        }

        private void TrackAim()
        {
            for (int i = 0; i < Input.touchCount; i++)
            {
                var touch = Input.GetTouch(i);
                if (touch.phase == TouchPhase.Began && aimFinger < 0 &&
                    (!EventSystem.current || !EventSystem.current.IsPointerOverGameObject(touch.fingerId)) && AimAt(touch.position, false))
                    aimFinger = touch.fingerId;
                if (aimFinger != touch.fingerId) continue;
                if (touch.phase == TouchPhase.Moved || touch.phase == TouchPhase.Ended) AimAt(touch.position, true);
                if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled) aimFinger = -1;
            }
            if (!Application.isEditor || Input.touchCount != 0) return;
            if (Input.GetMouseButtonDown(0) && (!EventSystem.current || !EventSystem.current.IsPointerOverGameObject()) &&
                AimAt(Input.mousePosition, false)) aimFinger = 100;
            if (aimFinger == 100 && Input.GetMouseButton(0)) AimAt(Input.mousePosition, true);
            if (Input.GetMouseButtonUp(0)) aimFinger = -1;
        }

        private bool AimAt(Vector2 point,bool dragging)
        {
            Ray ray = television.ScreenPointToRay(point);
            if (!new Plane(Vector3.up,Vector3.zero).Raycast(ray,out float distance)) return false;
            Vector3 landing = ray.GetPoint(distance);
            if (!dragging && (Mathf.Abs(landing.x) > Ground.PitchWidth / 2 + .5f || landing.z < -4 || landing.z > 10.5f))
                return false;
            aim = new BowlingAim(aim.Type,landing.x,landing.z,aim.Kph);
            return true;
        }

        private void TrackRelease()
        {
            if (releaseError.HasValue) return;
            bool tapped = Application.isEditor && Input.touchCount == 0 && Input.GetMouseButtonDown(0);
            for (int i = 0; i < Input.touchCount && !tapped; i++) tapped = Input.GetTouch(i).phase == TouchPhase.Began;
            if (tapped) releaseError = Mathf.RoundToInt((timer-RunUp)*1000);
        }

        private void ShowReleaseMeter(float w,float h)
        {
            float x = w - TimingWidth - 25, y = h - 52;
            float good = TimingWidth * PlayerBowling.GoodMs / (1000 * (RunUp + ReleaseTail));
            float perfect = TimingWidth * PlayerBowling.PerfectMs / (1000 * (RunUp + ReleaseTail));
            float center = x + TimingWidth * RunUp / (RunUp + ReleaseTail);
            Fill(new Rect(x-8,y-7,TimingWidth+16,42),Ink);
            Fill(new Rect(x,y,TimingWidth,12),Line);
            Fill(new Rect(center-good,y,good*2,12),Amber);
            Fill(new Rect(center-perfect,y,perfect*2,12),Mint);
            Fill(new Rect(center+TimingWidth * PlayerBowling.OverstepMs / (1000*(RunUp+ReleaseTail)),y,
                TimingWidth * (ReleaseTail-PlayerBowling.OverstepMs/1000f) / (RunUp+ReleaseTail),12),new Color(.75f,.24f,.22f));
            timingStart = x;
            timingCursor = Fill(new Rect(x,y-3,4,18),Ice);
            Text(x,y+12,TimingWidth,19,"TAP AT THE GREEN MARK",small,Ice);
        }

        private static string ReleaseLabel(ReleaseQuality quality) =>
            quality == ReleaseQuality.NoBall ? "OVERSTEP  /  NO BALL" : quality.ToString().ToUpperInvariant() + " RELEASE";
    }
}
