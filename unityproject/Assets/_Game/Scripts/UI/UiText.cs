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
            ["host"] = new("ЛОКАЛЬНЫЙ СЕРВЕР (ТЕСТ)", "ЖЕРГІЛІКТІ СЕРВЕР (ТЕСТ)", "LOCAL SERVER (TEST)"),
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
            ["connection_lost"] = new("Соединение с сервером потеряно", "Сервермен байланыс үзілді", "Connection to the server was lost"),
            ["create_lobby"] = new("СОЗДАТЬ ЛОББИ", "ЛОББИ ҚҰРУ", "CREATE LOBBY"),
            ["no_free_rooms"] = new("Свободных комнат нет, попробуй позже", "Бос бөлме жоқ, кейінірек байқап көр", "No free rooms, try again later"),
            ["room_lobby"] = new("Лобби {0} · без ботов", "{0} лоббиі · ботсыз", "{0}'s lobby · no bots"),
            ["bots_on"] = new("БОТЫ: ВКЛ", "БОТТАР: ҚОСУЛЫ", "BOTS: ON"),
            ["bots_off"] = new("БОТЫ: ВЫКЛ", "БОТТАР: ӨШІРУЛІ", "BOTS: OFF"),
            ["sensitivity"] = new("Чувствительность", "Сезімталдық", "Sensitivity"),
            ["play_online"] = new("ИГРАТЬ ОНЛАЙН", "ОНЛАЙН ОЙНАУ", "PLAY ONLINE"),
            ["servers"] = new("СЕРВЕРЫ", "СЕРВЕРЛЕР", "SERVERS"),
            ["servers_title"] = new("ПУБЛИЧНЫЕ СЕРВЕРЫ", "АШЫҚ СЕРВЕРЛЕР", "PUBLIC SERVERS"),
            ["refresh"] = new("ОБНОВИТЬ", "ЖАҢАРТУ", "REFRESH"),
            ["join_room"] = new("ВОЙТИ", "КІРУ", "JOIN"),
            ["searching"] = new("Ищем серверы...", "Серверлер ізделуде...", "Looking for servers..."),
            ["no_servers"] = new("Сейчас нет доступных серверов. Попробуй «Играть с ботами»", "Қазір қолжетімді сервер жоқ. «Боттармен ойнау» байқап көр", "No servers available right now. Try «Play with bots»"),
            ["room_waiting"] = new("Ожидание игроков", "Ойыншыларды күту", "Waiting for players"),
            ["room_round"] = new("Раунд {0} · счёт {1}:{2}", "{0}-раунд · есеп {1}:{2}", "Round {0} · score {1}:{2}"),
            ["room_match_over"] = new("Матч окончен, скоро новый", "Матч аяқталды, жаңасы басталады", "Match over, new one soon"),
            ["room_offline"] = new("Сервер не отвечает", "Сервер жауап бермейді", "Server is offline"),
            ["room_full"] = new("мест нет", "орын жоқ", "full"),
            ["room_bots"] = new("+{0} ботов", "+{0} бот", "+{0} bots"),
            ["room_local"] = new("Локальный сервер", "Жергілікті сервер", "Local server"),
            ["room_local_info"] = new("Этот компьютер · для теста", "Осы компьютер · тест үшін", "This computer · for testing"),
            ["room_name_1"] = new("Ёлочная площадь", "Шырша алаңы", "Tree Square"),
            ["room_name_2"] = new("Часовая башня", "Сағат мұнарасы", "Clock Tower"),
            ["room_name_3"] = new("Рождественская ярмарка", "Рождестволық жәрмеңке", "Christmas Market"),
            ["room_name_4"] = new("Караганда · Терриконы", "Қарағанды · Террикондар", "Karaganda · Terricons"),
        };

        public static string Get(string key) => Table.TryGetValue(key, out var text) ? text.Get(Localization.Current) : key;
    }
}
