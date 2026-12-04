# Christmas Hero Shooter

Новогодний hero shooter 3 на 3 для браузера. Шесть героев, одна зимняя карта, режим «Подарки»: на карте 15 подарков, команды тащат их в свою зону и крадут у соперника. Матч до двух побед.

Проект сделан на Terricon Christmas Gamedev Hackathon.

## Герои

| Герой | Роль |
|---|---|
| Щелкунчик | Урон |
| Мышиный король | Танк |
| Снегурочка | Урон |
| Дед Мороз | Поддержка |
| Ёлка | Хил |
| Снеговик | Танк |

## Управление

| Действие | Клавиша |
|---|---|
| Движение | WASD |
| Прицел | Мышь |
| Стрельба | ЛКМ |
| Рывок (на земле и в воздухе) | Shift |
| Подкат на бегу / присед | Ctrl или C |
| Прыжок | Space |
| Способность 1 | E |
| Способность 2 | F |
| Ульта | Q |
| Перезарядка | R |
| Таблица | Tab |
| Меню | Esc |

## Запуск и деплой

- В редакторе: сцена `Assets/_Game/Scenes/Prototype.unity`, Play. «Играть с ботами» работает офлайн, «Локальный сервер (тест)» есть только в редакторе
- Сборка: меню `Christmas → Build` (WebGL-клиент и Linux-сервер) в папку `Builds/`
- VM (Ubuntu): `deploy/setup-vm.sh` один раз, затем локально `deploy/deploy.sh user@IP`. В фаерволе открыть TCP 80, 443, 7781–7784
- На VM работают 4 публичные комнаты (`christmas-room@1..4`), каждая пишет статус в `https://IP.sslip.io/status/roomN.json`
- Игра открывается по `https://IP.sslip.io`: «Играть онлайн» выбирает комнату сама, «Серверы» показывает список комнат с игроками и счётом
- Ссылки: `?join=1` — быстрый вход, `?room=2` — конкретная комната, `&hero=Snowman&nick=Имя`

## Стек

- Unity 6000.6.12f1, URP
- Netcode for GameObjects 2.14, Unity Transport (WebSockets)
- Сборка: WebGL, сервер: Linux Dedicated Server

## Структура

```
unityproject/            Unity-проект
  Assets/_Game/Scripts/  код игры
  Assets/_Game/Data/     герои и правила (ScriptableObject)
  Assets/_Game/Art/      модели, материалы, шейдеры, VFX
  Assets/_Game/Audio/    музыка и звуки
  Assets/ThirdParty/     сторонние ассеты
```

## Ассеты и лицензии

Все сторонние ассеты распространяются под свободными лицензиями. Источники:

| Ассет | Автор | Лицензия | Ссылка |
|---|---|---|---|
| PT Sans (шрифт) | ParaType | SIL OFL 1.1 | https://fonts.google.com/specimen/PT+Sans |
| Universal Animation Library 1 и 2 (Standard) | Quaternius | CC0 | https://quaternius.itch.io/universal-animation-library |
| Character Animations (Free) | Kay Lousberg (KayKit) | CC0 | https://kaylousberg.itch.io/kaykit-character-animations |
| 100Avatars: XmasTree, Snowy, SaintClaus | Polygonal Mind | CC BY 4.0 | https://github.com/PolygonalMind/100Avatars |
| hatch santa (Дед Мороз) | nitwit.friends | CC BY 4.0 | https://sketchfab.com/3d-models/hatch-santa-435ed878c3654ef9af1bf2b8b3d34f4f |
| Living Snowman (Снеговик) | Asgart | CC BY 4.0 | https://sketchfab.com/3d-models/living-snowman-3d-character-vrchat-ready-95d033aa6b6943faa2c2bf798877e1b4 |
| Nutcracker (Щелкунчик, без подставки) | julialemke | CC BY 4.0 | https://sketchfab.com/3d-models/nutcracker-bb182cd70cd244b291ba0e3020f132ce |
| Снегурка (Снегурочка, упрощена) | sanya4694 | CC BY 4.0 | https://sketchfab.com/3d-models/323dcb057736485da7e5714a6ff18360 |
| Rubik Mono One (шрифт) | Hubert & Fischer | SIL OFL 1.1 | https://fonts.google.com/specimen/Rubik+Mono+One |
| Иконки способностей и HUD (30 шт., список в `Assets/_Game/Resources/Icons/IconCredits.txt`) | Lorc, Delapouite, Skoll, sbed, Caro Asercion — game-icons.net | CC BY 3.0 | https://game-icons.net |
| Particle Pack, Smoke Particles | Kenney | CC0 | https://kenney.nl/assets/particle-pack |
| Medieval Village MegaKit (дома, стены, крыши) | Quaternius | CC0 | https://opengameart.org/content/medieval-village-megakit |
| Fantasy Props MegaKit (лавки, бочки, скамейки) | Quaternius | CC0 | https://opengameart.org/content/fantasy-props-megakit |
| Holiday Bits (фонари, ёлка, подарки, снеговики) | Kay Lousberg (KayKit) | CC0 | https://kaylousberg.itch.io/holiday-bits |
| Holiday Kit (сугробы, венки, олени, сани) | Kenney | CC0 | https://opengameart.org/content/holiday-kit |
