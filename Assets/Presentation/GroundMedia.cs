using System;
using System.Collections.Generic;
using UnityEngine;

namespace RealGroundCricket.Presentation
{
    internal sealed class GroundSound
    {
        private readonly AudioSource ambient, effects;
        private readonly AudioClip hit, edge, whoosh, cheer, appeal;
        public bool Muted { get; private set; }
        private const int Rate = 22050;

        public GroundSound(GameObject host)
        {
            ambient = host.AddComponent<AudioSource>();
            ambient.clip = Synth("Crowd ambience",6,0); ambient.loop = true; ambient.volume = .35f; ambient.Play();
            effects = host.AddComponent<AudioSource>(); effects.volume = .49f;
            hit = Synth("Bat face crack",.19f,1); cheer = Synth("Crowd swell",2.3f,2); appeal = Synth("Appeal",.78f,3);
            whoosh = Synth("Bat swing",.15f,4);
            edge = Synth("Bat edge",.10f,5);
            SetMuted(PlayerPrefs.GetInt("rgc.mute",0) != 0);
        }

        public void PlayHit(bool edged) => effects.PlayOneShot(edged ? edge : hit);
        public void Whoosh(RealGroundCricket.MatchLogic.Timing timing) => effects.PlayOneShot(whoosh,
            timing == RealGroundCricket.MatchLogic.Timing.Early ? .55f : 1);
        public void Hush(bool hush) => ambient.volume = hush ? .07f : .35f;
        public void ToggleMute()
        {
            SetMuted(!Muted);
            PlayerPrefs.SetInt("rgc.mute",Muted ? 1 : 0);
        }

        private void SetMuted(bool mute) { Muted = mute; ambient.mute = effects.mute = mute; }
        public void Swell(bool lbw) { effects.PlayOneShot(cheer); if (lbw) effects.PlayOneShot(appeal,.72f); }

        private static AudioClip Synth(string name,float seconds,int type)
        {
            var rng = new System.Random(193 + type);
            var data = new float[(int)(seconds*Rate)];
            float low = 0, smoother = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = (float)i/Rate, white = (float)rng.NextDouble()*2-1;
                low += .16f * (white-low); smoother += .019f*(white-smoother);
                switch (type)
                {
                    case 0:
                        float loop = .38f + .09f*Mathf.Sin(t*Mathf.PI);
                        data[i] = (low*.63f + smoother*1.1f)*loop;
                        float edge = Mathf.Min(t,seconds-t);
                        data[i] *= .35f + .65f*Mathf.Clamp01(edge*38);
                        break;
                    case 1: data[i] = (white*.72f + .3f*Mathf.Sin(1570*t*Mathf.PI*2)) * Mathf.Exp(-t*41); break;
                    case 2:
                        float envelope = Mathf.Min(1,t*14) * Mathf.Max(0,1-t/seconds);
                        data[i] = (low*.8f + smoother + Mathf.Sin(t*2034)*.025f)*envelope;
                        break;
                    case 4:
                        data[i] = (white-low) * Mathf.Sin(t*Mathf.PI/seconds) * .34f;
                        break;
                    case 5:
                        data[i] = (.60f*Mathf.Sin(3170*t*Mathf.PI*2)+.40f*white)*Mathf.Exp(-t*85);
                        break;
                    default:
                        float cycle = Mathf.Repeat((183*t-21*t*t),1);
                        float pulse = Mathf.Pow(Mathf.Sin(cycle*Mathf.PI),3);
                        data[i] = (pulse*(.55f*low+.25f*Mathf.Sin(t*6797))+.13f*white)*Mathf.Sin(Mathf.PI*t/seconds);
                        break;
                }
            }
            var clip = AudioClip.Create(name,data.Length,1,Rate,false); clip.SetData(data,0); return clip;
        }
    }

    internal sealed class ScoreDisplay
    {
        private static readonly Color32 Background = new Color32(8,22,32,255);
        private static readonly Color32 Foreground = new Color32(164,245,207,255);
        private static readonly Dictionary<char,string> Glyph = new Dictionary<char,string>
        {
            {'0',"01110100011001110101110011000101110"}, {'1',"00100011000010000100001000010001110"},
            {'2',"01110100010000100110010001000011111"}, {'3',"11110000010000101110000010000111110"},
            {'4',"10000100101001011111000100001000010"}, {'5',"11111100001000011110000010000111110"},
            {'6',"01110100001000011110100011000101110"}, {'7',"11111000010001000100010000100001000"},
            {'8',"01110100011000101110100011000101110"}, {'9',"01110100011000101111000010000101110"},
            {'/',"00001000100001000100010000100010000"}, {'!',"00100001000010000100001000000000100"},
            {'O',"01110100011000110001100011000101110"}, {'U',"10001100011000110001100011000101110"},
            {'T',"11111001000010000100001000010000100"}, {'F',"11111100001000011110100001000010000"},
            {'R',"11110100011000111110100101000110001"}, {'S',"01111100001000001110000010000111110"},
            {'I',"11111001000010000100001000010011111"}, {'X',"10001100010101000100010101000110001"},
        };
        private readonly Texture2D texture = new Texture2D(192,96,TextureFormat.RGB24,false);
        private readonly Color32[] buffer = new Color32[192*96];

        public ScoreDisplay(Renderer renderer)
        {
            texture.filterMode = FilterMode.Point; texture.wrapMode = TextureWrapMode.Clamp;
            renderer.material.SetTexture("_BaseMap",texture);
            Set("0/0", "");
        }

        public void Set(string score,string eventText)
        {
            for (int i = 0; i < buffer.Length; i++) buffer[i] = Background;
            Draw(score,eventText.Length > 0 ? 57 : 32,4);
            Draw(eventText,14,5);
            texture.SetPixels32(buffer); texture.Apply(false,false);
        }

        private void Draw(string row,int bottom,int scale)
        {
            int left = (192-row.Length*6*scale)/2;
            for (int i = 0; i < row.Length; i++)
            {
                if (!Glyph.TryGetValue(row[i],out var pattern)) continue;
                for (int y = 0; y < 7; y++) for (int x = 0; x < 5; x++)
                {
                    if (pattern[(6-y)*5+x] != '1') continue;
                    for (int dy = 0; dy < scale; dy++) for (int dx = 0; dx < scale; dx++)
                        buffer[(bottom+y*scale+dy)*192 + left+(i*6+x)*scale+dx] = Foreground;
                }
            }
        }
    }
}
