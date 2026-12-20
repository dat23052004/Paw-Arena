using System;
using System.Collections.Generic;
using System.Text;
using PawArena.Core.Match;
using TMPro;
using UnityEngine;

namespace PawArena.Bootstrap
{
    /// <summary>Tracks the current local server's scores separately from saved personal records.</summary>
    public sealed class WinterStandings : MonoBehaviour
    {
        public const int Rows = 8;
        private const string LocalId = "local-player";
        [SerializeField] private TMP_Text[] _lines;
        private readonly List<Score> _scores = new();
        private AuthoritativeMatchServer _server;
        public string PartyNames { get; private set; } = "You";

        public void Configure(TMP_Text[] lines) => _lines = lines;

        private System.Collections.IEnumerator Start()
        {
            // LocalMatchSession constructs its server during Start.
            yield return null;
            _server = FindAnyObjectByType<LocalMatchSession>()?.Server;
            if (_server == null) { yield break; }
            _server.MatchScheduled += Scheduled;
            _server.ParticipantEliminated += Eliminated;
            _server.MatchResolved += Resolved;
            Scheduled(_server.CurrentAssignment);
        }

        private void OnDestroy()
        {
            if (_server == null) { return; }
            _server.MatchScheduled -= Scheduled;
            _server.ParticipantEliminated -= Eliminated;
            _server.MatchResolved -= Resolved;
        }

        private Score Find(string id)
        {
            foreach (var score in _scores)
            {
                if (score.Id == id) { return score; }
            }
            return null;
        }

        private void Scheduled(MatchAssignment assignment)
        {
            if (assignment != null)
            {
                foreach (var member in assignment.Participants)
                {
                    if (Find(member.PlayerId) != null) { continue; }
                    string name = member.IsBot ? member.PlayerId.Replace("bot-auto-", "Bot ") : member.PlayerId;
                    _scores.Add(new Score { Id = member.PlayerId, Name = member.PlayerId == LocalId ? "You" : name });
                }
            }
            Draw();
        }

        private void Eliminated(MatchElimination hit)
        {
            if (!hit.HasAttacker || hit.AttackerId == hit.PlayerId) { return; }
            var score = Find(hit.AttackerId);
            if (score == null) { return; }
            score.Values[0]++;
            Draw();
        }

        private void Resolved(MatchResult result)
        {
            var round = _server.CurrentAssignment;
            if (round == null || round.MatchId != result.MatchId) { return; }
            foreach (var member in round.Participants)
            {
                var score = Find(member.PlayerId);
                if (score == null) { continue; }
                if (result.IsWinner(member.PlayerId))
                {
                    score.Values[1]++;
                    score.Values[2] = Math.Max(score.Values[2], ++score.Streak);
                }
                else { score.Streak = 0; }
            }
            Draw();
        }

        private void Draw()
        {
            for (int column = 0; column < 3; column++)
            {
                _scores.Sort((a,b) =>
                {
                    int order = b.Values[column].CompareTo(a.Values[column]);
                    if (order != 0) { return order; }
                    if (a.Id == b.Id) { return 0; }
                    if (a.Id == LocalId || b.Id == LocalId) { return a.Id == LocalId ? -1 : 1; }
                    return string.CompareOrdinal(a.Id, b.Id);
                });
                for (int i = 0; i < Rows; i++)
                {
                    var line = _lines[column * Rows + i];
                    if (i >= _scores.Count) { line.text = ""; continue; }
                    var player = _scores[i];
                    string tint = player.Id == LocalId ? "68FFE0" : "FFFFFF";
                    line.text = $"<color=#{tint}>{SafeName(player.Name)}<pos=83%>{player.Values[column]:N0}</color>";
                }
            }

            // The local lobby knows human party members, not an online social graph.
            int row = 0;
            var names = new StringBuilder();
            foreach (var member in _server.Members)
            {
                if (member.IsBot) { continue; }
                string name = member.PlayerId == LocalId ? "You" : SafeName(member.PlayerId);
                if (row < Rows) { _lines[3 * Rows + row].text = name; names.AppendLine(name); }
                row++;
            }
            PartyNames = names.ToString().TrimEnd();
            for (; row < Rows; row++) { _lines[3 * Rows + row].text = ""; }
        }

        private static string SafeName(string name)
        {
            name = name.Replace("<", "").Replace(">", "");
            return name.Length > 15 ? name.Substring(0, 14) + "…" : name;
        }

        private sealed class Score
        {
            public string Id;
            public string Name;
            public int Streak;
            public readonly int[] Values = new int[3];
        }
    }
}
