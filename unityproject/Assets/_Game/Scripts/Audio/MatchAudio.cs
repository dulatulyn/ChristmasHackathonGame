using System.Collections;
using System.Collections.Generic;
using Christmas.Core;
using Christmas.GameMode;
using Christmas.Heroes;
using Christmas.Net;
using Christmas.UI;
using Unity.Netcode;
using UnityEngine;

namespace Christmas.Audio
{
    public class MatchAudio : MonoBehaviour
    {
        readonly Dictionary<Gift, GiftState> giftStates = new();
        readonly Dictionary<Gift, ulong> giftCarriers = new();
        MatchPhase lastPhase = MatchPhase.Warmup;
        int lastRound;
        int lastTick;
        bool tracked;
        Coroutine banter;

        void Update()
        {
            var manager = NetworkManager.Singleton;
            bool online = manager != null && manager.IsListening && manager.IsClient;
            bool inGame = online && HeroAvatar.Local != null;
            GameAudio.SetAmbience(inGame);
            var match = MatchManager.Instance;
            if (!online || match == null || !match.IsSpawned)
            {
                GameAudio.SetMusic(MusicTrack.Menu);
                tracked = false;
                giftStates.Clear();
                return;
            }

            GameAudio.SetMusic(inGame && match.Phase.Value is MatchPhase.Countdown or MatchPhase.Playing or MatchPhase.RoundOver ? MusicTrack.Battle : MusicTrack.Menu);
            TrackPhase(match);
            TrackGifts();
        }

        void TrackPhase(MatchManager match)
        {
            var phase = match.Phase.Value;
            if (!tracked)
            {
                tracked = true;
                lastPhase = phase;
                lastRound = match.Round.Value;
                return;
            }

            if (phase == MatchPhase.Countdown)
            {
                int tick = Mathf.CeilToInt(match.PhaseRemaining);
                if (tick != lastTick && tick is >= 1 and <= 3) GameAudio.PlayUi(Sfx.Countdown, 0.6f);
                lastTick = tick;
            }

            if (phase == lastPhase && match.Round.Value == lastRound) return;
            var previous = lastPhase;
            lastPhase = phase;
            lastRound = match.Round.Value;
            var local = HeroAvatar.Local;
            var team = local != null ? local.Team.Value : Team.None;

            switch (phase)
            {
                case MatchPhase.Countdown:
                    if (match.Round.Value <= 1 || Random.value < 0.4f) StartBanter(match);
                    break;
                case MatchPhase.Playing when previous == MatchPhase.Countdown:
                    GameAudio.PlayUi(Sfx.RoundStart, 0.55f);
                    break;
                case MatchPhase.RoundOver:
                    var winner = match.LastWinner.Value;
                    if (winner != Team.None && team != Team.None) GameAudio.PlayUi(winner == team ? Sfx.RoundWin : Sfx.RoundLose, 0.7f);
                    break;
                case MatchPhase.MatchOver:
                    bool won = MatchManager.IsDeathmatch
                        ? PlayerSession.Local != null && match.MatchWinnerName.Value.ToString() == PlayerSession.Local.DisplayName
                        : match.MatchWinner.Value != Team.None && match.MatchWinner.Value == team;
                    if (won) GameAudio.PlayVictory();
                    else GameAudio.PlayUi(Sfx.RoundLose, 0.7f);
                    StartCoroutine(GrantWish(MatchManager.IsDeathmatch ? "narrator_wish_dm"
                        : MatchManager.IsSnowball ? (match.MatchWinner.Value == Team.None ? "narrator_wish_draw" : "narrator_snow_win")
                        : match.MatchWinner.Value == Team.Red ? "narrator_wish_red"
                        : match.MatchWinner.Value == Team.Blue ? "narrator_wish_blue"
                        : "narrator_wish_draw"));
                    break;
            }
        }

        void TrackGifts()
        {
            var local = HeroAvatar.Local;
            foreach (var gift in Gift.All)
            {
                if (gift == null || !gift.IsSpawned) continue;
                var state = gift.State.Value;
                ulong carrierId = gift.CarrierId.Value;
                if (!giftStates.TryGetValue(gift, out var previous))
                {
                    giftStates[gift] = state;
                    giftCarriers[gift] = carrierId;
                    continue;
                }
                if (state == previous) continue;
                giftStates[gift] = state;
                var carrier = gift.Carrier;
                Vector3 at = gift.transform.position;

                if (state == GiftState.Carried)
                {
                    giftCarriers[gift] = carrierId;
                    GameAudio.Play(previous == GiftState.InZone ? Sfx.GiftSteal : Sfx.GiftPickup, at, 0.7f, 30f);
                    if (carrier != null && carrier == local) carrier.GetComponent<HeroAudio>()?.SayGift("pickup");
                }
                else if (state == GiftState.InZone && previous == GiftState.Carried)
                {
                    giftCarriers.TryGetValue(gift, out ulong deliveredBy);
                    var deliverer = Combat.Health.FindAvatar(deliveredBy);
                    bool ours = local != null && gift.ZoneTeam.Value == local.Team.Value;
                    if (ours) GameAudio.PlayUi(Sfx.GiftDeliver, 0.6f);
                    else GameAudio.Play(Sfx.GiftDeliver, at, 0.6f, 40f);
                    if (deliverer != null && deliverer == local) deliverer.GetComponent<HeroAudio>()?.SayGift("deliver");
                }
            }
        }

        void StartBanter(MatchManager match)
        {
            var local = HeroAvatar.Local;
            if (local == null || local.Definition == null) return;
            if (banter != null) StopCoroutine(banter);
            banter = StartCoroutine(Banter(local, match.MatchNumber.Value * 97 + match.Round.Value * 13 + (int)local.Team.Value));
        }

        IEnumerator Banter(HeroAvatar local, int seed)
        {
            yield return new WaitForSeconds(0.6f);
            while (MatchIntro.Playing || Time.time < MatchIntro.NarrationUntil) yield return null;
            yield return new WaitForSeconds(0.3f);
            var heroes = new Dictionary<HeroId, HeroAvatar>();
            foreach (var avatar in HeroAvatar.All)
            {
                if (avatar == null || avatar.Definition == null) continue;
                if (avatar != local && !avatar.IsAllyOf(local)) continue;
                heroes.TryAdd(avatar.Hero.Value, avatar);
            }

            var options = new List<Dialogue>();
            if (!MatchManager.IsDeathmatch)
            {
                foreach (var dialogue in VoiceLines.Dialogues)
                {
                    if (heroes.ContainsKey(dialogue.First) && heroes.ContainsKey(dialogue.Second) && dialogue.First != dialogue.Second) options.Add(dialogue);
                }
            }

            if (options.Count == 0)
            {
                local.GetComponent<HeroAudio>()?.Say("start", 0.9f, true);
                yield break;
            }

            var chosen = options[new System.Random(seed).Next(options.Count)];
            yield return Speak(heroes[chosen.First], chosen.Opening);
            yield return new WaitForSeconds(0.25f);
            yield return Speak(heroes[chosen.Second], chosen.Reply);
            banter = null;
        }

        static IEnumerator GrantWish(string clip)
        {
            yield return new WaitForSeconds(1.8f);
            GameAudio.PlayVoice(clip, null, 1f);
        }

        static IEnumerator Speak(HeroAvatar speaker, VoiceLine line)
        {
            if (speaker == null || speaker.Definition == null) yield break;
            float length = GameAudio.PlayVoice(line.Clip, null, 0.95f);
            if (length <= 0f) yield break;
            Subtitles.Show(speaker.Definition.displayName.ToString(), line.Text.ToString(), length + 0.2f, speaker.Definition.color);
            yield return new WaitForSeconds(length);
        }
    }
}
