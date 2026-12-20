using PawArena.Core.Profiles;
using PawArena.Core.Services;
using PawArena.Gameplay.Maps;
using PawArena.Gameplay.Player;
using PawArena.UI.Events;
using PawArena.UI.Navigation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PawArena.Bootstrap
{
    public sealed class WinterLobby : MonoBehaviour
    {
        public Transform dial, egg, display;
        public TMP_Text[] records;
        public Transform[] stations;
        public ArenaMapCatalog catalog;
        public GameObject sky;
        public ParticleSystem flurries;
        private UIManager _navigation;
        private SeasonHud _hud;
        private Transform _player;
        private IProfileService _profile;
        [SerializeField, Min(1)] private float _viewRange = 5.96f;
        [SerializeField, Min(1)] private float _wheelRange = 5.8f;
        [SerializeField, Min(1)] private float _eggRange = 4.65f;
        [SerializeField] private WinterEggPanel.Art _eggArt;
        private ArenaMapLoader _loader;
        private WinterEntryRing[] _rings;
        private WinterKiosk _bundle, _eggs;
        private WinterEggPanel _panel;
        private GameObject _key;
        private Button[] _buttons;
        private bool _isBrowsing;
        private Camera _camera;
        public void ConfigureEggs(WinterEggPanel.Art art) => _eggArt = art;

        private void Start()
        {
            _navigation = FindAnyObjectByType<UIManager>();
            _hud = FindAnyObjectByType<SeasonHud>();
            _loader = FindAnyObjectByType<ArenaMapLoader>();
            _rings = GetComponentsInChildren<WinterEntryRing>();
            foreach (var ring in _rings)
            {
                var station = ring;
                station.OnEnter.AddListener(() => EnterStation(station.name));
            }
            _bundle = stations[3].GetComponent<WinterKiosk>();
            _eggs = stations[4].GetComponent<WinterKiosk>();
            _key = _bundle.transform.Find("View key").gameObject;
            _buttons = new Button[stations.Length];
            AddButton(0, "Spin", new Vector3(0,.76f,-2.954f),2.81f,1.49f);
            AddButton(3, "View", new Vector3(-3.545f,1,-2.208f),1.63f,1);
            for (int i=5;i<=9;i++)
            {
                AddButton(i,"Read "+stations[i].name, new Vector3(0,i==5 ? 2.5f : 3.25f,-.45f),5.3f,i==5 ? 5 : 6.5f);
            }
            if (_hud) _hud.StationKey += HandleKey;
            var player = GameObject.Find("Actors/Player");
            _player = player != null ? player.transform : FindAnyObjectByType<CatPlayerController>()?.transform;
        }

        private void RefreshRecords(PlayerStatsData stats)
        {
            records[0].text = stats.Knockouts.ToString("N0");
            records[1].text = stats.Wins.ToString("N0");
            records[2].text = stats.BestWinStreak.ToString("N0");
        }

        private void OnDestroy()
        {
            if (_hud) _hud.StationKey -= HandleKey;
            if (_panel) Destroy(_panel.gameObject);
            if (_profile != null) _profile.StatsChanged -= RefreshRecords;
        }

        private void Update()
        {
            if (_profile == null && ServiceRegistry.TryGet(out _profile))
            {
                RefreshRecords(_profile.Stats);
                _profile.StatsChanged += RefreshRecords;
            }
            if (!_camera) _camera = Camera.main;
            bool inPlaza = _player && (_loader == null || _loader.CurrentMap == null ||
                (transform.InverseTransformPoint(_player.position).sqrMagnitude < 28*28 &&
                (!_camera || transform.InverseTransformPoint(_camera.transform.position).sqrMagnitude < 30*30)));
            if (sky.activeSelf != inPlaza)
            {
                sky.SetActive(inPlaza);
                flurries.gameObject.SetActive(inPlaza);
            }
            bool ready = inPlaza && _navigation && _hud && _navigation.CurrentScreen == UIScreenId.None;
            foreach (var ring in _rings)
                ring.CheckPosition(_player ? _player.position : default, inPlaza, ready);

            bool browse = ready && InRange(4, _eggRange + (_isBrowsing ? .45f : 0f));
            if (browse != _isBrowsing) SetBrowsing(browse);
            for (int i=0;i<_buttons.Length;i++)
            {
                var button = _buttons[i];
                if (!button) continue;
                bool show = ready && !browse && InRange(i, i==3 ? _viewRange : i==0 ? _wheelRange : 5.2f);
                if (button.gameObject.activeSelf != show) button.gameObject.SetActive(show);
                if (i==3 && _key.activeSelf != show) _key.SetActive(show);
            }
        }

        private void OnDisable()
        {
            if (_isBrowsing) SetBrowsing(false);
            if (_key) _key.SetActive(false);
            if (_buttons != null) foreach (var b in _buttons) if (b) b.gameObject.SetActive(false);
        }

        private bool InRange(int index,float range)
        {
            var pos = stations[index].InverseTransformPoint(_player.position);
            var center = _player.position - stations[index].position;
            if (index == 3 && _buttons[index])
            {
                var fromSign = _player.position - _buttons[index].transform.position;
                if (fromSign.sqrMagnitude < 3.5f*3.5f) return true;
            }
            center.y = 0;
            return pos.z < .3f && Mathf.Abs(pos.y) < 2.6f && center.sqrMagnitude <= range*range;
        }

        private void SetBrowsing(bool show)
        {
            if (show && !_panel)
            {
                var root = new GameObject("Winter egg preview", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
                root.SetActive(false);
                root.transform.SetParent(_eggs.transform, false);
                _panel = root.AddComponent<WinterEggPanel>();
                _panel.Initialize(_eggs,_eggArt);
            }
            _isBrowsing = show;
            if (_eggs) _eggs.Browse(show);
            if (_panel) _panel.gameObject.SetActive(show);
        }

        // A transparent hit area on the actual sign. No screen-space button follows the player.
        private void AddButton(int index,string label,Vector3 point,float width,float height)
        {
            var hit = new GameObject(label+" hit",typeof(RectTransform),typeof(Canvas),
                typeof(GraphicRaycaster),typeof(Image),typeof(Button));
            hit.SetActive(false);
            var rt=(RectTransform)hit.transform;
            rt.SetParent(stations[index],false);
            rt.localPosition=point;
            rt.localScale=Vector3.one*.01f;
            rt.sizeDelta=new Vector2(width,height)*100;
            var canvas=hit.GetComponent<Canvas>();
            canvas.renderMode=RenderMode.WorldSpace;
            canvas.worldCamera=Camera.main;
            var button=_buttons[index]=hit.GetComponent<Button>();
            button.targetGraphic=button.GetComponent<Image>();
            button.image.color=Color.clear;
            button.transition=Selectable.Transition.None;
            button.navigation=new Navigation { mode=Navigation.Mode.None };
            button.onClick.AddListener(()=>Visit(index));
        }

        private void EnterStation(string station)
        {
            if (!_hud) return;
            var social = FindAnyObjectByType<PlazaSocial>();
            if (station == "Ranked" && social) social.OpenRanked();
            else if (station == "Arenas" && social) social.OpenArenas();
            else if (station == "Krampus") _hud.OpenKrampus();
        }

        private void HandleKey(char key)
        {
            if (_isBrowsing && _panel) _panel.Shortcut(key);
            else if (key=='E') Visit(3);
        }

        private void Visit(int index)
        {
            if (!_buttons[index].isActiveAndEnabled || _navigation.CurrentScreen != UIScreenId.None) return;
            switch (index)
            {
                case 0: _hud.ShowPage(3); break;
                case 3: _hud.ShowBundle(_bundle.BundleId); break;
                case 5: _hud.OpenNews(); break;
                case 6: case 7: case 8: _hud.OpenRecords(); break;
                case 9:
                    var social = FindAnyObjectByType<PlazaSocial>();
                    if (social) social.OpenInvite();
                    else _hud.Directory("Friends", GetComponent<WinterStandings>().PartyNames, "In this lobby");
                    break;
            }
        }
    }
}
