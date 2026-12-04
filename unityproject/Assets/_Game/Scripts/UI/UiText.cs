using System.Collections.Generic;
using Christmas.Core;

namespace Christmas.UI
{
    public static class UiText
    {
        public const string GameTitle = "GIFT RUSH";

        static readonly Dictionary<string, LocalizedText> Table = new()
        {
            ["subtitle"] = new("Новогодняя битва 3 на 3 за подарки", "Сыйлықтар үшін 3-ке 3 жаңажылдық шайқас", "3v3 New Year battle for gifts"),
            ["play_bots"] = new("ИГРАТЬ С БОТАМИ", "БОТТАРМЕН ОЙНАУ", "PLAY WITH BOTS"),
            ["host"] = new("СОЗДАТЬ СЕРВЕР", "СЕРВЕР ҚҰРУ", "HOST GAME"),
            ["join"] = new("ПОДКЛЮЧИТЬСЯ", "ҚОСЫЛУ", "JOIN"),
            ["address"] = new("Адрес сервера (пусто — этот компьютер)", "Сервер мекенжайы (бос — осы компьютер)", "Server address (empty — this computer)"),
            ["nickname"] = new("Твой ник", "Лақап атың", "Your nickname"),
            ["language"] = new("Язык", "Тіл", "Language"),
            ["connecting"] = new("Подключение...", "Қосылуда...", "Connecting..."),
            ["server_running"] = new("Сервер запущен", "Сервер іске қосылды", "Server is running"),
            ["players"] = new("Игроков", "Ойыншылар", "Players"),
            ["stop"] = new("ОСТАНОВИТЬ", "ТОҚТАТУ", "STOP"),
            ["choose_hero"] = new("ВЫБЕРИ ГЕРОЯ", "КЕЙІПКЕРДІ ТАҢДА", "CHOOSE YOUR HERO"),
            ["fight"] = new("В БОЙ!", "ШАЙҚАСҚА!", "FIGHT!"),
            ["team"] = new("Команда", "Команда", "Team"),
            ["red"] = new("КРАСНЫЕ", "ҚЫЗЫЛДАР", "RED"),
            ["blue"] = new("СИНИЕ", "КӨКТЕР", "BLUE"),
            ["resume"] = new("ПРОДОЛЖИТЬ", "ЖАЛҒАСТЫРУ", "RESUME"),
            ["change_hero"] = new("СМЕНИТЬ ГЕРОЯ", "КЕЙІПКЕРДІ АУЫСТЫРУ", "CHANGE HERO"),
            ["change_team"] = new("СМЕНИТЬ КОМАНДУ", "КОМАНДАНЫ АУЫСТЫРУ", "SWITCH TEAM"),
            ["leave"] = new("ВЫЙТИ В МЕНЮ", "МӘЗІРГЕ ШЫҒУ", "MAIN MENU"),
            ["back"] = new("НАЗАД", "АРТҚА", "BACK"),
            ["pause"] = new("ПАУЗА", "ҮЗІЛІС", "PAUSED"),
            ["health"] = new("Здоровье", "Денсаулық", "Health"),
            ["speed"] = new("Скорость", "Жылдамдық", "Speed"),
            ["weapon"] = new("Оружие", "Қару", "Weapon"),
            ["dps"] = new("урона/с", "зақым/с", "dmg/s"),
            ["gifts"] = new("Подарков за раз", "Бір рет көтеретін сыйлық", "Gifts carried"),
            ["role_Damage"] = new("УРОН", "ШАБУЫЛ", "DAMAGE"),
            ["role_Tank"] = new("ТАНК", "ТАНК", "TANK"),
            ["role_Support"] = new("ПОДДЕРЖКА", "ҚОЛДАУ", "SUPPORT"),
            ["credits"] = new("Terricon Christmas Hackathon · 2026", "Terricon Christmas Hackathon · 2026", "Terricon Christmas Hackathon · 2026"),
            ["failed"] = new("Не удалось подключиться", "Қосылу мүмкін болмады", "Connection failed"),
        };

        public static string Get(string key) => Table.TryGetValue(key, out var text) ? text.Get(Localization.Current) : key;
    }
}
