using System.Collections.Generic;
using Christmas.Combat;
using Christmas.Core;
using Christmas.GameMode;
using Christmas.Net;
using Christmas.Heroes;
using Unity.Netcode;
using UnityEngine;

namespace Christmas.UI
{
    public class DebugHud : MonoBehaviour
    {
        struct FeedEntry
        {
            public string Text;
            public Color Color;
            public float Time;
        }

        const float FeedLifetime = 6f;

        readonly List<FeedEntry> feed = new();
        float hitMarkerUntil;
        float hurtUntil;
        int spectateIndex;
        GUIStyle center;
        GUIStyle big;
        GUIStyle right;
        Texture2D white;

        void OnEnable()
        {
            Health.AnyDamaged += OnAnyDamaged;
            Health.AnyKilled += OnAnyKilled;
        }

        void OnDisable()
        {
            Health.AnyDamaged -= OnAnyDamaged;
            Health.AnyKilled -= OnAnyKilled;
        }

        void OnAnyDamaged(Health target, float amount, Vector3 point, ulong attackerId)
        {
            var local = HeroAvatar.Local;
            if (local == null) return;
            if (attackerId == local.NetworkObjectId && target.Avatar != local) hitMarkerUntil = Time.time + 0.15f;
            if (target.Avatar == local) hurtUntil = Time.time + 0.25f;
        }

        void OnAnyKilled(HeroAvatar killer, HeroAvatar victim)
        {
            string killerName = NameOf(killer);
            string victimName = NameOf(victim);
            string text = killer == null || killer == victim ? $"{victimName} выбыл" : $"{killerName} → {victimName}";
            feed.Add(new FeedEntry { Text = text, Color = killer != null ? killer.Team.Value.ToColor() : Color.white, Time = Time.time });
            if (feed.Count > 6) feed.RemoveAt(0);
        }

        static string NameOf(HeroAvatar avatar)
        {
            if (avatar == null) return "?";
            string hero = avatar.Definition != null ? avatar.Definition.displayName.ru : "";
            return avatar.TryGetSession(out var session) ? $"{session.DisplayName} ({hero})" : hero;
        }

        void Update()
        {
            var local = HeroAvatar.Local;
            var cam = ThirdPersonCamera.Instance;
            if (local == null || cam == null) return;

            if (local.Health.IsDead.Value)
            {
                var allies = HeroAvatar.All.FindAll(a => a != local && a.Team.Value == local.Team.Value && a.Health.IsAlive);
                if (GameInput.PointerPressed) spectateIndex++;
                cam.Target = allies.Count > 0 ? allies[spectateIndex % allies.Count].transform : local.transform;
            }
            else if (cam.Target != local.transform)
            {
                cam.SnapBehind(local.transform);
            }
        }

        void OnGUI()
        {
            GameFonts.ApplyToGui();
            EnsureStyles();
            float scale = UiScale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float w = Screen.width / scale;
            float h = Screen.height / scale;
            DrawMatch(w, h);
            if (GameInput.ScoreboardHeld) DrawScoreboard(w, h);

            var local = HeroAvatar.Local;
            if (local == null || local.Definition == null) return;

            if (Time.time < hurtUntil) Box(new Rect(0, 0, w, h), new Color(0.8f, 0f, 0f, 0.18f));

            DrawFeed(w);
            DrawGiftStatus(w, h, local);

            if (local.Health.IsDead.Value)
            {
                double remaining = local.Health.RespawnAt.Value - (NetworkManager.Singleton != null ? NetworkManager.Singleton.ServerTime.Time : 0);
                GUI.Label(new Rect(0, h * 0.3f, w, 40), $"Возрождение через {Mathf.Max(0, Mathf.CeilToInt((float)remaining))}", big);
                var target = ThirdPersonCamera.Instance != null ? ThirdPersonCamera.Instance.Target : null;
                var watched = target != null ? target.GetComponent<HeroAvatar>() : null;
                if (watched != null && watched != local) GUI.Label(new Rect(0, h * 0.3f + 40, w, 24), $"Наблюдение: {NameOf(watched)} · клик — следующий", center);
                return;
            }

            DrawCrosshair(w, h, local);
            DrawHealth(h, local);
            DrawAmmo(w, h, local);
            DrawAbilities(w, h, local);
        }

        void DrawMatch(float w, float h)
        {
            var match = MatchManager.Instance;
            if (match == null) return;

            Rect bar = new(w / 2 - 210, 10, 420, 52);
            Box(bar, new Color(0f, 0f, 0f, 0.55f));
            int seconds = Mathf.CeilToInt(match.PhaseRemaining);
            string clock = $"{seconds / 60}:{seconds % 60:00}";
            string middle = match.Phase.Value switch
            {
                MatchPhase.Warmup => "Разминка",
                MatchPhase.Countdown => $"Раунд {match.Round.Value}",
                MatchPhase.Playing => match.Overtime.Value ? $"Овертайм {clock}" : $"Раунд {match.Round.Value} · {clock}",
                MatchPhase.RoundOver => "Раунд окончен",
                _ => "Матч окончен",
            };
            var redStyle = new GUIStyle(big) { fontSize = 22, normal = { textColor = Team.Red.ToColor() } };
            var blueStyle = new GUIStyle(big) { fontSize = 22, normal = { textColor = Team.Blue.ToColor() } };
            GUI.Label(new Rect(bar.x + 8, bar.y + 4, 90, 28), $"{match.RedGifts.Value}", redStyle);
            GUI.Label(new Rect(bar.xMax - 98, bar.y + 4, 90, 28), $"{match.BlueGifts.Value}", blueStyle);
            GUI.Label(new Rect(bar.x, bar.y + 2, bar.width, 26), middle, center);
            GUI.Label(new Rect(bar.x, bar.y + 26, bar.width, 22), $"Раунды  {match.RedRounds.Value} : {match.BlueRounds.Value}  · до {match.Rules.roundsToWin} побед", center);

            string banner = match.Phase.Value switch
            {
                MatchPhase.Countdown => $"Раунд {match.Round.Value} начнётся через {seconds}",
                MatchPhase.RoundOver => match.LastWinner.Value == Team.None ? "Ничья в раунде" : $"{match.LastWinner.Value.DisplayName()} выиграли раунд!",
                MatchPhase.MatchOver => match.RedRounds.Value == match.BlueRounds.Value ? "Ничья!" : $"Победа: {(match.RedRounds.Value > match.BlueRounds.Value ? Team.Red : Team.Blue).DisplayName()}!",
                MatchPhase.Warmup => "Разминка: выбери героя, матч скоро начнётся",
                _ => null,
            };
            if (banner != null) GUI.Label(new Rect(0, h * 0.22f, w, 40), banner, big);

            bool showHint = match.Phase.Value == MatchPhase.Warmup || match.Phase.Value == MatchPhase.Countdown
                || (match.Phase.Value == MatchPhase.Playing && match.Round.Value == 1 && match.Rules.roundDuration - match.PhaseRemaining < 20f);
            if (showHint)
            {
                Rect hint = new(w / 2 - 320, h * 0.22f + 44, 640, 60);
                Box(hint, new Color(0f, 0f, 0f, 0.45f));
                GUI.Label(hint, "Собирай подарки и неси их в круг своей команды. В круге соперника можно украсть подарок. Больше подарков к концу раунда — победа. ЛКМ — стрельба, R — перезарядка, Shift — рывок, Ctrl/C — подкат, E / F / Q — способности, Tab — таблица.", center);
            }
        }

        void DrawGiftStatus(float w, float h, HeroAvatar local)
        {
            int carried = Gift.CountCarriedBy(local);
            if (carried > 0) GUI.Label(new Rect(0, h - 150, w, 26), $"Несёшь подарков: {carried} / {local.Definition.giftCapacity} — беги в свой круг!", center);

            var enemyZone = GiftZone.For(local.Team.Value.Opponent());
            if (enemyZone != null && local.Health.IsAlive && enemyZone.Contains(local.transform.position) && Gift.CountInZone(enemyZone.team) > 0)
                GUI.Label(new Rect(0, h - 175, w, 26), "Крадёшь подарок... стой в круге", center);
        }

        void DrawScoreboard(float w, float h)
        {
            Rect panel = new(w / 2 - 300, h / 2 - 160, 600, 320);
            Box(panel, new Color(0f, 0f, 0f, 0.75f));
            float y = panel.y + 10;
            GUI.Label(new Rect(panel.x, y, panel.width, 26), "Игрок · Герой · Убийства / Смерти · Подарки", center);
            y += 30;
            foreach (var team in new[] { Team.Red, Team.Blue })
            {
                var style = new GUIStyle(center) { fontSize = 14, normal = { textColor = team.ToColor() } };
                GUI.Label(new Rect(panel.x, y, panel.width, 24), team.DisplayName(), style);
                y += 24;
                foreach (var session in PlayerSession.All)
                {
                    if (session.Team.Value != team) continue;
                    string hero = session.HasHero.Value ? session.Hero.Value.ToString() : "—";
                    GUI.Label(new Rect(panel.x, y, panel.width, 22), $"{session.DisplayName}{(session.IsBot.Value ? " (бот)" : "")} · {hero} · {session.Kills.Value} / {session.Deaths.Value} · {session.GiftsDelivered.Value}", center);
                    y += 22;
                }
                y += 10;
            }
        }

        void DrawCrosshair(float w, float h, HeroAvatar local)
        {
            Color color = Time.time < hitMarkerUntil ? new Color(1f, 0.3f, 0.3f) : Color.white;
            float size = local.Abilities.State.Value == HeroState.Sniper ? 10f : 6f;
            Box(new Rect(w / 2 - 1, h / 2 - size - 4, 2, size), color);
            Box(new Rect(w / 2 - 1, h / 2 + 4, 2, size), color);
            Box(new Rect(w / 2 - size - 4, h / 2 - 1, size, 2), color);
            Box(new Rect(w / 2 + 4, h / 2 - 1, size, 2), color);
        }

        void DrawHealth(float h, HeroAvatar local)
        {
            var health = local.Health;
            Rect frame = new(24, h - 70, 280, 26);
            Box(frame, new Color(0f, 0f, 0f, 0.55f));
            Box(new Rect(frame.x + 2, frame.y + 2, (frame.width - 4) * health.Fraction, frame.height - 4), Color.Lerp(new Color(0.9f, 0.2f, 0.2f), new Color(0.3f, 0.9f, 0.4f), health.Fraction));
            GUI.Label(frame, $"{Mathf.CeilToInt(health.Current.Value)} / {Mathf.CeilToInt(health.Max)}", center);
            GUI.Label(new Rect(24, h - 98, 400, 24), $"{local.Definition.displayName.ru} · {local.Team.Value.DisplayName()}{StatusText(local)}");
        }

        static string StatusText(HeroAvatar local)
        {
            string s = "";
            if (local.Status.Stunned.Value) s += " · оглушён";
            if (local.Status.MoveMultiplier.Value < 0.99f) s += " · замедлен";
            if (local.Status.Poisoned.Value) s += " · отравлен";
            return s;
        }

        void DrawAmmo(float w, float h, HeroAvatar local)
        {
            var weapon = local.Weapon;
            var stats = weapon.CurrentStats;
            if (stats == null) return;
            string text;
            if (local.Abilities.State.Value == HeroState.Sniper) text = $"Снайперка: {local.Abilities.StateCharges.Value}";
            else if (stats.HasInfiniteAmmo) text = "∞";
            else if (weapon.Reloading) text = $"Перезарядка {Mathf.RoundToInt(weapon.ReloadProgress * 100)}%";
            else text = $"{weapon.Ammo} / {stats.magazineSize}";
            GUI.Label(new Rect(w - 324, h - 70, 300, 26), $"{stats.name.ru}   {text}", right);
        }

        void DrawAbilities(float w, float h, HeroAvatar local)
        {
            var abilities = local.Abilities;
            var def = local.Definition;
            string[] keys = { "E", "F", "Q" };
            AbilitySlot[] slots = { AbilitySlot.Ability1, AbilitySlot.Ability2, AbilitySlot.Ultimate };
            float size = 74f;
            float x0 = w / 2 - (size * 3 + 16) / 2;
            for (int i = 0; i < 3; i++)
            {
                Rect r = new(x0 + i * (size + 8), h - size - 24, size, size);
                var stats = def.GetAbility(slots[i]);
                float fraction = abilities.CooldownFraction(slots[i]);
                bool ready = slots[i] == AbilitySlot.Ultimate ? abilities.UltReady : fraction <= 0f;
                Box(r, ready ? new Color(0.15f, 0.45f, 0.25f, 0.85f) : new Color(0f, 0f, 0f, 0.6f));
                if (!ready) Box(new Rect(r.x, r.y + r.height * (1f - fraction), r.width, r.height * fraction), new Color(1f, 1f, 1f, 0.12f));

                string status = slots[i] == AbilitySlot.Ultimate
                    ? (abilities.State.Value != HeroState.None ? $"{abilities.StateRemaining:0.0}" : $"{Mathf.FloorToInt(abilities.UltFraction * 100)}%")
                    : (ready ? "" : $"{abilities.CooldownRemaining(slots[i]):0.0}");
                GUI.Label(new Rect(r.x, r.y + 4, r.width, 20), keys[i], center);
                GUI.Label(new Rect(r.x + 2, r.y + 24, r.width - 4, 30), stats.name.ru, center);
                GUI.Label(new Rect(r.x, r.y + r.height - 24, r.width, 20), status, center);
            }
        }

        void DrawFeed(float w)
        {
            float y = 16f;
            for (int i = feed.Count - 1; i >= 0; i--)
            {
                if (Time.time - feed[i].Time > FeedLifetime) continue;
                var previous = GUI.color;
                GUI.color = feed[i].Color;
                GUI.Label(new Rect(w - 420, y, 400, 22), feed[i].Text, right);
                GUI.color = previous;
                y += 22f;
            }
        }

        void Box(Rect rect, Color color)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, white);
            GUI.color = previous;
        }

        public static float UiScale => Mathf.Max(1f, Screen.height / 820f);

        void EnsureStyles()
        {
            if (white != null) return;
            white = Texture2D.whiteTexture;
            center = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true, fontSize = 13 };
            big = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 28, font = GameFonts.Bold };
            right = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleRight, fontSize = 14 };
        }
    }
}
