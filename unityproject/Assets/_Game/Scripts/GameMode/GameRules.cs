using UnityEngine;

namespace Christmas.GameMode
{
    [CreateAssetMenu(menuName = "Christmas/Game Rules", fileName = "GameRules")]
    public class GameRules : ScriptableObject
    {
        [Header("Match")]
        [Min(1)] public int playersPerTeam = 3;
        [Min(1)] public int roundsToWin = 2;
        [Min(10)] public float roundDuration = 300f;
        [Min(0)] public float preRoundCountdown = 5f;
        [Min(0)] public float postRoundDelay = 6f;
        [Min(0)] public float overtimeDuration = 60f;

        [Header("Deathmatch")]
        [Min(30)] public float deathmatchDuration = 300f;
        [Min(1)] public int deathmatchKillTarget = 20;

        [Header("Gifts")]
        [Min(1)] public int giftsOnMap = 15;
        public bool canStealFromEnemyZone = true;
        [Min(0)] public float stealTime = 1.5f;
        public bool dropGiftsOnDeath = true;
        [Min(0)] public float droppedGiftResetTime = 20f;

        [Header("Respawn")]
        [Min(0)] public float respawnDelay = 5f;

        [Header("Bots")]
        public bool fillEmptySlotsWithBots = true;
    }
}
