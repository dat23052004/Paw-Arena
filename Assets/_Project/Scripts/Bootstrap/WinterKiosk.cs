using System;
using PawArena.Core.Services;
using PawArena.LiveEvents;
using TMPro;
using UnityEngine;

namespace PawArena.Bootstrap
{
    /// <summary>Coordinates the timed stage changes and the live labels above each winter display.</summary>
    public sealed class WinterKiosk : MonoBehaviour
    {
        public enum Kind { Eggs, Bundles, Krampus }
        [Serializable]
        public struct Act
        {
            public Transform Root, Model, Header, Lights;
            public TMP_Text Clock, Status;
            public Transform[] Bars;
            public string BundleId, EggId;
        }
        [SerializeField] private Kind _kind;
        [SerializeField] private Act[] _acts;
        [SerializeField, Min(4)] private float _secondsPerAct = 10;
        private ILiveEventService _live;
        private int _index = -1;
        private float _nextRefresh;
        private Camera _camera;
        public string BundleId => _acts[Mathf.Max(_index,0)].BundleId;
        private bool _browsing;
        private float _offset;
        private float _changedAt = -1;
        public string EggId => _acts[Mathf.Max(_index,0)].EggId;

        public void Browse(bool active)
        {
            if (_browsing == active) return;
            if (!active) _offset = (Mathf.Max(_index,0)+.5f)*_secondsPerAct - Time.time;
            _browsing = active;
            Animate(Time.time);
        }

        public void NextEgg()
        {
            if (!_browsing) return;
            _acts[_index].Root.gameObject.SetActive(false);
            _index = (_index+1)%_acts.Length;
            _changedAt = Time.time;
            _acts[_index].Root.gameObject.SetActive(true);
            Animate(Time.time);
        }

        public void Configure(Kind kind, float seconds, params Act[] acts)
        {
            _kind = kind;
            _acts = acts;
            _secondsPerAct = seconds;
            for (int i=0; i<acts.Length; i++) { acts[i].Root.gameObject.SetActive(i==0); }
        }

        private void Update()
        {
            Animate(Time.time);
        }

        private void Animate(float t)
        {
            float seconds = Mathf.Max(4, _secondsPerAct);
            int index = _browsing ? Mathf.Max(0,_index) : Mathf.FloorToInt((t+_offset) / seconds) % _acts.Length;
            if (t >= _nextRefresh)
            {
                _nextRefresh = t + .5f;
                if (_live == null) { ServiceRegistry.TryGet(out _live); }
                if (!_camera) { _camera = Camera.main; }
                Refresh(_acts[index]);
            }
            if (_index != index)
            {
                if (_index >= 0) { _acts[_index].Root.gameObject.SetActive(false); }
                _index = index;
                _acts[index].Root.gameObject.SetActive(true);
                Refresh(_acts[index]);
            }
            var act = _acts[index];
            float u = Mathf.Repeat(t+_offset,seconds);
            float enter = _browsing || _acts.Length == 1 ? 1 : Mathf.SmoothStep(0,1,Mathf.Clamp01(Mathf.Min(u, seconds-u)/.58f));
            float scale = .01f + .99f*enter + .082f*Mathf.Sin(enter*Mathf.PI*2)*enter;
            act.Model.localScale = Vector3.one * scale;
            act.Header.localScale = Vector3.one * Mathf.SmoothStep(0,1,enter);
            if (_camera)
            {
                Vector3 toSign = act.Header.position - _camera.transform.position;
                bool visible = !_browsing && Vector3.Dot(toSign,transform.forward) > 0 && toSign.sqrMagnitude < 36*36;
                if (visible != act.Header.gameObject.activeSelf) { act.Header.gameObject.SetActive(visible); }
                if (visible) { act.Header.rotation = _camera.transform.rotation; }
            }
            if (_kind == Kind.Eggs)
            {
                float reveal = Mathf.Clamp01((t - _changedAt) / .56f);
                float bounce = Mathf.Sin(reveal * Mathf.PI);
                act.Model.localScale *= 1 - .25f * (1 - reveal) + .11f * bounce;
                act.Model.localPosition = Vector3.up*(2.18f+(_browsing ? .56f : 0) + .21f * bounce +.14f*Mathf.Sin(t*2.3f)-1.54f*(1-enter));
                act.Model.localRotation = Quaternion.Euler(3*Mathf.Sin(t*1.7f),27*Mathf.Sin(t*1.06f)+(1-enter)*140 + 105 * (1 - reveal) * (1 - reveal),5*Mathf.Cos(2.1f*t));
            }
            else
            {
                act.Model.localPosition = Vector3.up*(.42f-.39f*(1-enter));
                act.Model.localRotation = Quaternion.Euler(0,13*Mathf.Sin(t*.97f)+112*(1-enter),0);
            }
            act.Lights.localRotation = Quaternion.Euler(0, 28*t+110*(1-enter),0);
            act.Lights.localScale = Vector3.one*(1+.055f*Mathf.Sin(t*3)+.18f*(1-enter));
            if (act.Bars == null) { return; }
            for (int i=0; i<act.Bars.Length; i++)
            {
                float v = Mathf.Sin(6.28f*t+i*1.7f);
                act.Bars[i].localScale = new Vector3(1,.51f+.95f*v*v,1);
            }
        }

        private void Refresh(Act act)
        {
            if (_live == null || !act.Clock || _live.Definition == null) { return; }
            TimeSpan left = _live.EventTimeRemaining;
            if (_kind == Kind.Bundles)
            {
                foreach (var offer in _live.Definition.Bundles)
                {
                    if (offer.BundleId != act.BundleId) { continue; }
                    left = _live.GetAvailabilityTimeRemaining(offer.EndHourOffset);
                    act.Status.text = _live.IsBundlePurchased(act.BundleId) ? "OWNED" : $"{offer.SalePrice:N0} Prime";
                    break;
                }
            }
            else
            {
                if (_kind == Kind.Krampus && ServiceRegistry.TryGet<PawArena.Core.Profiles.IProfileService>(out var service)
                    && service is PawArena.Core.Profiles.ProfileService profile)
                {
                    var revenge = profile.Krampus;
                    left = revenge.Remaining;
                    var n = revenge.State.Spins;
                    act.Status.text = !revenge.Active ? "" : n>0 ? $"{n} spin{(n==1?"":"s")} ready" : "2 KOs = 1 Spin";
                }
                else
                {
                    var wheel = _live.ActiveWheel;
                    if (wheel != null) { left = _live.GetAvailabilityTimeRemaining(wheel.EndHourOffset); }
                    int free = _live.FreeSpinsRemaining;
                    act.Status.text = wheel == null ? "Wheel closed" : free > 0 ? $"{free} free spin{(free==1?"":"s")} ready" :
                        $"Next spin in {_live.NextFreeSpinTimeRemaining:hh\\:mm\\:ss}";
                }
            }
            act.Clock.text = left.TotalSeconds <= 0 ? "Event ended" :
                $"Ends in {left.Days}d {left.Hours:00}h {left.Minutes:00}m {left.Seconds:00}s";
        }
    }
}
