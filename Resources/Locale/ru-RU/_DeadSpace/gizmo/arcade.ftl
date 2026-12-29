# Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

gizmo-arcade-hangar = Картридж DOOM • Ангар
gizmo-arcade-castle = Картридж Wolfenstein 3D • Замок
gizmo-arcade-health = ЗД {$hp}%   БРОНЯ {$armor}%   БК {$ammo}
gizmo-arcade-keys = WASD шаг  Стрелки поворот  E дверь  Пробел огонь  V вид  M карта  P пауза
gizmo-arcade-focus = Нажми на игру для управления
gizmo-arcade-lift = Найди лифт. Нажми E внутри.
gizmo-arcade-switch = Найди выключатель за дверью EXIT.
gizmo-arcade-help = В пустом :game оставь одну строку loadmap с названием карты. Проверь через :make game. Запуск на терминале через :run. Запись на картридж через :flashcart. Готовые картриджи есть в 3D-принтере.
gizmo-arcade-gun-0 = Кулак
gizmo-arcade-gun-1 = Пистолет
gizmo-arcade-gun-2 = Дробовик
gizmo-arcade-gun-3 = Автомат
gizmo-arcade-gun-4 = Ракетница
gizmo-arcade-gun-5 = Мультитул
gizmo-arcade-hint-1 = Подойди ближе и повернись к цели.
gizmo-arcade-hint-2 = Предмет подобран
gizmo-arcade-hint-3 = Нет патронов
gizmo-arcade-hint-4 = Тайник найден
gizmo-arcade-status-1 = Уровень пройден
gizmo-arcade-status-2 = Игра окончена
gizmo-arcade-status-3 = Секретный выход
gizmo-arcade-status-4 = Пауза   P продолжить
ent-GizmoGameCartridgeHangar = Картридж DOOM • Ангар
    .desc = Вставьте в дисплей или КПК. Нажмите V, чтобы переключить графику.
ent-GizmoGameCartridgeCastle = Картридж Wolfenstein 3D • Замок
    .desc = Вставьте в дисплей или КПК. Нажмите V, чтобы переключить графику.

gizmo-map-busy = Сохрани файл. Выйди из :ui и открой пустой файл или замени текущий командой :map! с названием уровня.
gizmo-map-error-size = До 64 строк по 64 клетки одинаковой ширины. Проверь длину строк и пустые строки.
gizmo-map-error-symbol = Неизвестный или повторный символ карты. См. :help map.
gizmo-map-error-number = Проверь число и допустимый диапазон.
gizmo-map-error-format = Проверь разделы и параметры карты через :help map.
gizmo-map-error-start = На карте нужна одна точка старта.
gizmo-map-error-budget = Предел карты превышен. Допускается до 32 дверей, 24 врагов, 192 объектов и 1024 граней.
gizmo-map-error-border = Замкни карту стенами. Выход X можно поставить в стену.
gizmo-map-error-exit = От старта должен быть проход к стене с выходом X.
gizmo-map-error-door = Оставь клетку пола между дверями.
gizmo-map-error-position = Эта точка вне помещения, в двери или слишком близко к стене.
gizmo-guide-map =
    В пустом файле набери :map. Получится короткая игра с видом от первого лица.
    :map WL6 откроет весь замок. :map E1M1 откроет расстановку в ангаре.
    :map! заменит текущий текст. Сохрани его перед заменой.
    :make game проверяет, :run запускает, :flashcart пишет на картридж.
    :design задаёт правила, theme doom или theme wolf выбирает графику и оружие.
    После :map идут строки карты от 3×3 до 64×64. Внешний ряд замкни стенами.
    # стена, . пол, P старт, X кнопка выхода в стене, E солдат, D дверь, S тайник.
    W оружие, + лечение, A патроны. В ангаре I бес, B бочка, ~ кислота.
    В замке R тело охранника, F элитник, K пёс, H аптечка, L лифт, Y и Z тайники. Знак ! ставят у тайного выхода.
    Цифры 2..9 и буквы a b c задают стены замка. Малые d..v задают декор.
    В :design можно назначить символу действие. Например, tile P spawn east
    tile # wall STARTAN3   tile D door BIGDOOR2   tile X exit SW1STRTN
    tile Z enemy imp 80   tile G item shotgun   tile T floor 16
    Каждое правило пишется на своей строке. В замке используй стены W1..W12.
    Высота пола для doom от -64 до 64. За один шаг можно подняться на 24.
    Для точного ангара оставь base E1M1 и :objects. Строка start 1056 -3616 90 задаёт старт и угол.
    Координаты в единицах DOOM. Добавь строку imp 1056 -3456 80 или перенеси существующего врага.
    Чтобы заменить отделку, вставь paint BROWN1 TEKWALL1 перед :objects.
    До 32000 символов, 32 дверей, 192 объектов вместе с 24 врагами и 1024 граней.
    Владелец игры переключает вид на стене клавишей V. У зрителей остаётся собственный переключатель в окне.
    В :design добавь skin guard fox, чтобы заменить солдата лисой. Чтобы поставить дерево, напиши tile T decor plant 40 и поставь T на карте.
    В теме doom строка tile E enemy guard 30 48 задаёт 30 здоровья и пол высотой 48. Для стрельбы важен открытый проход, высота цели не мешает.
    В ангаре команды sector и vertex ставь после base E1M1 перед :objects. Посмотреть границы сектора можно через :geo 40.
    sector 40 0 96 200 задаёт номер, пол, потолок и свет. Двери и подвижные сектора 59 и 70 менять нельзя.
    vertex 1088 -3680 1096 -3680 переносит общую вершину. Допускается 16 переносов на расстояние до 256 единиц. Стены не должны пересекаться.
    Для расстановки декора в :objects напиши decor 1056 -3540 plant. Подробнее в :help sprites.

gizmo-sprite-search = Поиск по имени или RSI
gizmo-sprite-path = Вставить ссылку
gizmo-sprite-empty = Нет совпадений
gizmo-sprite-file = Сначала открой :game
gizmo-map-locked = Дверь или подвижный сектор
gizmo-map-error-geometry = Проверь вершины и высоты. Сверь исходные координаты через :geo и номер сектора.
gizmo-map-error-picture = Такого спрайта нет в каталоге. Введи :sprites и выбери картинку.
gizmo-guide-sprites =
    Набери sprites в sh или :sprites в редакторе. Для поиска добавь часть имени, например :sprites fox или :sprites tools.
    Стрелки листают страницы. Нажми имя для вставки в игру. Кнопка # вставит полную ссылку в кавычках.
    В :game пиши sprite pet 60 80 fox внутри обработчика. Вариант со ссылкой выглядит так.
    sprite pet 60 80 "Mobs/Animals/fox.rsi#fox"
    В :design меняй вид игровых объектов через skin guard fox. Это не меняет поведение и здоровье врага.
    Для декора добавь tile T decor plant 40, затем отметь место буквой T. Высота от 4 до 64. Декор можно проходить насквозь.
    В :objects для ангара используй decor 1056 -3540 plant. На одной карте можно выбрать до 16 разных картинок.
    Работают только имена и точные ссылки из каталога. Для полной ссылки важен регистр букв.

gizmo-studio-title = Гизмо   /   Редактор карт
gizmo-studio-pen = Кисть
gizmo-studio-rect = Рамка
gizmo-studio-fill = Заливка
gizmo-studio-pick = Пипетка
gizmo-studio-pan = Сдвиг
gizmo-studio-objects = Объекты
gizmo-studio-undo = Отменить
gizmo-studio-redo = Вернуть
gizmo-studio-tiles = Клетки карты
gizmo-studio-wall = Стена
gizmo-studio-floor = Пол
gizmo-studio-door = Дверь
gizmo-studio-secret = Тайник
gizmo-studio-spawn = Старт
gizmo-studio-exit = Выход
gizmo-studio-enemy = Противник
gizmo-studio-gun = Оружие
gizmo-studio-ammo = Патроны
gizmo-studio-health = Аптечка
gizmo-studio-acid = Кислота
gizmo-studio-barrel = Бочка
gizmo-studio-new = Размер и тема
gizmo-studio-create = Новая карта
gizmo-studio-validate = Проверить путь
gizmo-studio-from = Старт с клетки
gizmo-studio-test = Выбор старта
gizmo-studio-play = Играть
gizmo-studio-code = В код
gizmo-studio-art = Спрайт или ключ
gizmo-studio-id = Уникальное имя объекта
gizmo-studio-place = Поставить
gizmo-studio-hint = ЛКМ рисует, ПКМ стирает. Колесо меняет масштаб. Голубая точка отмечает объект.
gizmo-studio-fromhint = Выбери свободную клетку. Точка старта в коде останется на месте.
gizmo-studio-fields = Имя из a-z, цифр и _. Для zone укажи ширину и высоту через пробел, для door имя ключа или оставь пустым. Спрайты в :sprites.
gizmo-studio-size = Ширина и высота от 3 до 64 клеток
gizmo-studio-valid = Карта готова. Клеток в пути с учётом дверей
gizmo-studio-library = Мои карты
gizmo-studio-game = Карты игры
gizmo-studio-mapname = Имя карты
gizmo-studio-gamename = Имя игры
gizmo-studio-save = Сохранить
gizmo-studio-refresh = Обновить
gizmo-studio-load = Открыть
gizmo-studio-delete = Удалить
gizmo-studio-link = Добавить выбранную карту
gizmo-studio-up = Выше
gizmo-studio-down = Ниже
gizmo-studio-remove = Убрать
gizmo-studio-bind = Связать
gizmo-studio-unlink = Отвязать
gizmo-studio-assemble = Собрать игру в код
gizmo-studio-snapshot = Берёт сохранённые версии карт. Запиши результат через :flashcart. Переиздай картридж после изменений.
gizmo-studio-empty = Выбери карту
gizmo-studio-nogame = Новая игра
gizmo-studio-choose = Выбери сохранённую карту. В игре может быть до 16 карт.
gizmo-studio-levels = Порядок
gizmo-studio-name = Начни имя с латинской буквы. Дальше можно a-z, 0-9 и _. До 24 знаков.
gizmo-studio-savefirst = Сохрани карту и свяжи список уровней с игрой перед сборкой.
gizmo-studio-ok = Готово
gizmo-studio-no-game = Сначала запусти карту в терминале
gizmo-studio-busy = Подожди полсекунды и повтори действие
gizmo-studio-confirm = Нажми ещё раз для подтверждения
gizmo-studio-replace = Сборка заменит текст игры. Повтори сборку для подтверждения.
gizmo-studio-single = Открой клеточную карту, ангар или план с :rooms. Для второго уровня используй :mapedit 2.
gizmo-studio-linked = Карта используется в игре. Сначала убери её из списка уровней и сохрани связь.
gizmo-studio-missing = Карта или игра не найдена. Обнови список.
gizmo-studio-storage = Не удалось прочитать или сохранить библиотеку. Оставь карту открытой.
gizmo-studio-stale = Библиотека изменилась. Проверь обновлённый список и повтори действие.
gizmo-studio-limit = Игра не помещается. Пределы проекта составляют 32 000 знаков, 1 600 строк и 16 уровней. В строке может быть до 200 знаков.

gizmo-guide-studio =
    Игровой терминал «Пиксель». Подробности и примеры в кнопке «?».
    В игровом терминале «Пиксель» выберите формат и создайте проект
    В GizmoHUB сохраните код, интерфейс и уровни одной игрой
    Нажмите «Проверить всю игру», затем «Запустить». Для записи вставьте картридж
    Платформы, прыжки и взрывы описаны в :help platform
    Комнаты с высотой, наклонные стены и ангар смотри в :help rooms
    :mapedit открывает редактор. Для второго уровня набери :mapedit 2
    Чтобы сохранить один уровень, откройте GizmoHUB в редакторе карты
    Для всей игры выберите GizmoHUB вверху окна. Билд записывает игру на картридж
    :run 3 2 тест с клетки. :inspect пауза, событие и переменные
    X растёт вправо, Y вниз. Начало в левом верхнем углу, клетка 1 1
    :rules после карты. Примеры с именами, координатами и картинками
    put red 3 2 key gold    door gate 5 2 red    zone room 6 2 3 4
    put doc 4 3 npc medibot    put panel 6 5 button terminal
    put wolf 8 3 guard bear    enemy wolf 50 2 4 330 12 guard
    Режимы hunt guard flee passive. Дальность в единицах, в клетке 64
    weapon 2 25 3 48 -   слот, урон, задержка в тиках, патроны, вид
    anim panel use battery terminal   фазы idle walk shot use dead
    :script допускает on start, tick, timer, exit и события с именем
    on enter room, leave, pickup, interact, use, death. Завершай блоки end
    door управляется через open close lock unlock. Объекты через spawn hide
    give take heal damage armor ammo score light message win lose
    sound gun_laser 65. Выберите эффект в атласе звуков. Громкость 0..100.
    :hud   :help hud   :crew   :sudoku   :snake
    Q выбор предмета, X применить, F фонарь, E действие
    :next между уровнями. Для победы по условию укажи goal script в :rules

gizmo-studio-keys = WASD шаг   E действие   Q рюкзак   X предмет   F свет   V вид   M карта   P пауза
gizmo-studio-locked = Дверь заперта

gizmo-settings-title = Гизмос  /  Настройки платы
gizmo-settings-parameters = Параметры программы
gizmo-settings-enabled = Включено
gizmo-settings-reset = Сбросить
gizmo-settings-defaults = Вернуть все исходные
gizmo-settings-apply = Сохранить на плату
gizmo-settings-hardware = Отдельная команда для оборудования
gizmo-settings-run = Выполнить
gizmo-settings-field = Проверь значение поля
gizmo-settings-denied = Отключено
gizmo-settings-stale = Параметры устарели. Открой настройки мультитулом ещё раз
gizmo-settings-command = Проверь команду и наличие модуля
gizmo-settings-busy = Подожди и повтори сохранение
gizmo-studio-project = Сохранить проект
gizmo-studio-order = Число уровней изменилось. Проверь порядок карт в редакторе
gizmo-studio-duplicate = Две версии одной карты. Сохрани одну из них под другим именем
gizmo-studio-sudoku = В редакторе есть текст. Для замены введи :sudoku! или :snake!
gizmo-studio-hudhint = Открой игру или введи :game, затем :hud
gizmo-studio-projectsave = Сохранён проект
gizmo-studio-filename = Откройте :hub и задайте имя

gizmo-crew-title = Гизмос  /  Персонажи
gizmo-crew-manifest = Манифест станции
gizmo-crew-find = Имя или должность
gizmo-crew-refresh = Обновить
gizmo-crew-take = Снять образ
gizmo-crew-hint = Сохранятся внешность и одежда на момент выбора
gizmo-crew-library = Профессии и мои образы
gizmo-crew-copy = Скопировать код
gizmo-crew-copied = Код скопирован. Его можно вставить в поле спрайта
gizmo-crew-insert = Вставить в игру
gizmo-crew-empty = Никого не найдено
gizmo-crew-absent = Обнови список. Персонаж или его ID недоступны
gizmo-crew-full = В библиотеке уже 32 образа
gizmo-crew-busy = Подожди полсекунды и повтори действие
gizmo-crew-storage = Не удалось сохранить образ
gizmo-crew-saved = Образ сохранён
gizmo-crew-crew_chief = Старший инженер
gizmo-crew-crew_engineer = Инженер
gizmo-crew-crew_doctor = Врач
gizmo-crew-crew_clown = Клоун
gizmo-crew-crew_security = Офицер СБ
gizmo-crew-crew_chef = Шеф-повар
gizmo-crew-crew_botanist = Ботаник

gizmo-guide-game-ui =
    :hud открывает интерфейс игры. :hud 2 открывает второй уровень.
    Для старта с нуля введите :sudoku или :snake в пустом файле.
    В :game пишите :hud после кода. Карта необязательна.
    <screen dock="bottom"><readout value="{ "{" }health{ "}" }" unit="HP"/></screen>
    top и bottom заменяют штатную панель. overlay выводит её поверх игры.
    full занимает всё окно. Сетка cells поддерживает до 16 на 16 клеток.
    <cells id="area" cols="3" rows="2" value="{ "{" }field{ "}" }" tiles="mint,apple"/>
    field = "12...." покажет блок и яблоко. Без tiles видны цифры.
    <dpad id="pad" up="W" left="A" stop="Пауза" right="D" down="S"/>
    layout="line" выводит кнопки в ряд. Значения up, left, stop, right, down сохраняются.
    on click area получает uicell от 0, uix и uiy от 1, uivalue как текст.
    Для шутера доступны health, armor, ammo, kills, gun, level, message.
    :crew берёт форму из манифеста. Вставьте код в sprite или put.
    sprite doc 60 80 crew_doctor   /   put doc 3 2 npc crew_doctor
    В :hub выберите репозиторий. Введите имя и нажмите «Сохранить игру».
gizmo-guide-settings =
    До первого on объявите config number low = 10
    Также доступны config bool и config text.
    Откройте настройки мультитулом. Измените поля и сохраните на плату.
    Сбросьте отдельное поле или все, затем сохраните.
    Для команд оборудования есть отдельная строка.

gizmo-map-error-rooms = Нужен замкнутый контур комнаты
gizmo-map-error-overlap = Стены пересекаются или комнаты наложены одна на другую

gizmo-studio-normal = Обычная
gizmo-studio-rooms = Комнаты
gizmo-studio-select = Сектор
gizmo-studio-vertex = Вершины
gizmo-studio-room = Комната
gizmo-studio-close = Замкнуть
gizmo-studio-plans = Карты с высотой
gizmo-studio-blank = С нуля
gizmo-studio-example = Пример комнат
gizmo-studio-base = Ангар
gizmo-studio-grid = Клеточная карта
gizmo-studio-snap = Шаг
gizmo-studio-ceiling = Потолок
gizmo-studio-light = Свет
gizmo-studio-apply = Применить
gizmo-studio-drop = Удалить сектор
gizmo-studio-restore = Сбросить высоты
gizmo-studio-newroom = Новая комната
gizmo-studio-verify = Проверить
gizmo-studio-at = Старт с точки
gizmo-studio-sectors = Секторов
gizmo-studio-values = Пол от -256 до 256, потолок до 512. Оставь не менее 56 в высоту. Свет от 0 до 255.
gizmo-studio-extra = Для start укажи угол от -360 до 360, для врагов здоровье от 1 до 500, для decor имя из :sprites.
gizmo-studio-vertices = У комнаты от 3 до 16 разных углов. Нажми первую точку, чтобы замкнуть контур.
gizmo-studio-near = Захвати точку на конце стены. Колесом можно приблизить карту.
gizmo-studio-outer = Для выхода выбери внешнюю стену обычной комнаты.
gizmo-studio-tool-select = Нажми на комнату, задай высоты и свет слева и нажми «Применить». ПКМ двигает карту, колесо меняет масштаб.
gizmo-studio-tool-vertex = Перетащи угол стены. Общие вершины двигаются вместе. Колесо приближает карту к указателю.
gizmo-studio-tool-room = ЛКМ ставит угол, ПКМ убирает последний. Замкни контур по первой точке. Общая стена станет проходом.
gizmo-studio-tool-exit = Нажми на внешнюю стену, чтобы поставить выключатель выхода. Повторный клик уберёт его.
gizmo-studio-tool-objects = ЛКМ ставит или переносит объект, ПКМ убирает. Справа укажи угол старта, здоровье врага или имя спрайта.
gizmo-studio-tool-pan = Зажми кнопку мыши и двигай карту. Колесо меняет масштаб, 1:1 показывает карту целиком.
gizmo-studio-tool-test = Выбери свободное место внутри комнаты. Проверка не изменит старт игрока.

gizmo-guide-rooms =
    :mapedit открывает текущий уровень. Для ангара набери :map E1M1, затем :mapedit
    Слева выбери «С нуля» или «Пример комнат». Шаг задаёт привязку к сетке
    Комната. Поставь углы левой кнопкой. Правая убирает последний угол
    Нажми первую точку. Общая часть стен двух комнат станет проходом
    Для двери нарисуй узкую комнату между залами и выбери тип door или secret
    Сектор. Задай высоты пола, потолка и свет. Нажми «Применить»
    Для ступени оставь подъём до 24. Высота комнаты от 56, проход шире 24
    Вершины. Перетащи угол. В ангаре можно сдвинуть 16 вершин на 256 каждая
    Объекты. Поставь start и укажи угол. 0 вправо, 90 вверх. ПКМ удаляет объект
    Выход. Нажми на внешнюю стену. В игре подойди и нажми E
    Проверить, Играть, В код. «Сохранить» запишет и незаконченный план
    До 48 комнат, 192 углов всего, от 3 до 16 на комнату. X вправо, Y вверх
    :design
    theme doom
    :rooms
    room normal 0 128 200 STARTAN3 0,0 !256,0 256,-192 0,-192
    :objects
    start 64 -96 0
    Первые три числа задают пол, потолок и свет. Знак ! ставит выход на следующую стену
    Сценарий и интерфейс идут после :objects. См. :help rules и :help hud

gizmo-studio-unfinished = Сначала замкни контур или убери оставшиеся точки правой кнопкой мыши.

gizmo-studio-platforms = Платформер
gizmo-studio-ledge = Платформа
gizmo-studio-spring = Пружина
gizmo-studio-gold = Золото
gizmo-studio-sidevalid = Карта собрана. Проверь прыжки через «Играть».
gizmo-side-score = СЧЁТ { $score }
gizmo-side-goal = Доберись до выхода. Стреляй по бочкам с расстояния.
gizmo-side-keys = A D шаг   W прыжок   S вниз   Shift бег   Пробел огонь   E действие

gizmo-guide-platform =
    В :mapedit выбери «Платформер». Для пустой карты задай тему side
    A D или стрелки двигают героя. W прыгает, S пропускает платформу
    Shift ускоряет. Пробел стреляет. E открывает дверь. X на карте означает выход
    Знак = пропускает снизу, ^ подбрасывает, $ даёт 25 очков, ~ наносит урон
    B взрывается от выстрела. На противника E можно прыгнуть сверху
    Под theme side задай skin player crew_doctor или skin guard medibot
    В :script команда fx blast 5 4 даёт вспышку в клетке 5 4 без урона
    Виды blast, sparks, stars, dust, smoke. Одновременно видно до 8 эффектов
    :help rules покажет зоны и события, :help hud разметку счёта

gizmo-work-title = Пиксель   /   Игровой терминал
gizmo-work-new = Создать игру
gizmo-work-load = Загрузить проект
gizmo-work-fps = 3D
gizmo-work-side = 2D
gizmo-work-ui = Без карты
gizmo-work-read = Считать
gizmo-work-eject = Извлечь
gizmo-work-create = Создать проект
gizmo-work-open = Открыть
gizmo-work-refresh = Обновить
gizmo-work-delete = Удалить
gizmo-work-personal = Проекты привязаны к вашему аккаунту
gizmo-work-capacity = До 16 уровней на игру
gizmo-work-limits = 32 000 знаков и 1 600 строк на проект
gizmo-work-home = Проекты
gizmo-work-name = Имя проекта
gizmo-work-save = Сохранить
gizmo-work-check = Проверить всю игру
gizmo-work-run = Запустить
gizmo-work-build = Билд на картридж
gizmo-work-code = Код
gizmo-work-markup = Интерфейс
gizmo-work-maps = Карты
gizmo-work-choose = Выберите формат и пример или загрузите сохранённую игру. Для работы картридж не нужен.
gizmo-work-rooms = Комнаты с разной высотой
gizmo-work-hangar = Ангар
gizmo-work-castle = Замок
gizmo-work-maze = Лаборатория с пропуском
gizmo-work-blank3 = Новый план комнат
gizmo-work-jump = Орбита   /   Платформер
gizmo-work-blankside = Пустой платформер
gizmo-work-snake = Змейка
gizmo-work-sudoku = Судоку
gizmo-work-hamster = Хомяк и яблоки
gizmo-work-rescue = Спасти Иана
gizmo-work-rescue-hint = Отнесите аптечку врачу. Нажмите E рядом с врачом, потом рядом с Ианом.
gizmo-work-picnic = Космопикник
gizmo-work-picnic-hint = Соберите три фрукта и доберитесь до повара. A и D для движения, W для прыжка.
gizmo-work-pairs = Зоопары
gizmo-work-pairs-hint = Запомните зверей и нажмите «Спрятать». Найдите все 18 пар за минимум попыток.
gizmo-work-blankui = Счётчик с кнопкой
gizmo-work-demo0 = 3D     /     Вид от первого лица
gizmo-work-demo1 = 2D     /     Вид сбоку
gizmo-work-demo2 = UI     /     Игра без карты
gizmo-work-summary0 = Рисуйте комнаты, открывайте двери и меняйте высоту секторов.
gizmo-work-summary1 = Стройте платформы, ставьте пружины и взрывайте бочки.
gizmo-work-summary2 = Правила задаёт код. Игровое поле и кнопки задаёт разметка.
gizmo-work-draw = Пример готовой комнаты. Новый план откроется пустым.
gizmo-work-editing = Пишите код, настройте интерфейс и проверьте игру перед записью.
gizmo-work-discard = Есть несохранённые изменения. Нажмите ещё раз, чтобы их отбросить.
gizmo-work-limit = До 32 000 знаков, 1 600 строк по 200 знаков и 16 уровней. Добавляйте уровни кнопкой внизу.
gizmo-work-sprites = Найти спрайт
gizmo-work-insert = Вставить
gizmo-work-crew = Экипаж
gizmo-work-panel = Панель
gizmo-work-replacehud = Повторите нажатие, чтобы заменить разметку образцом панели.
gizmo-work-label = Текст
gizmo-work-progress = Шкала
gizmo-work-button = Кнопка
gizmo-work-placeholder = Добавьте разметку или нажмите «Панель»
gizmo-work-restart = Обновить
gizmo-work-step = Шаг
gizmo-work-hint = Нажмите на игру для управления. «Запустить» откроет окно.
gizmo-work-addlevel = Добавить уровень
gizmo-work-copy = Дублировать
gizmo-work-earlier = Выше
gizmo-work-later = Ниже
gizmo-work-cut = Удалить уровень
gizmo-work-instructions = Справочник
gizmo-work-level = Уровень
gizmo-work-preview = Предпросмотр
gizmo-work-updated = Предпросмотр обновлён
gizmo-work-fix = Ошибка в проекте
gizmo-work-layout = Интерфейс   /   GizmoUI
gizmo-work-program = Код уровня   /   ГизмоСкрипт
gizmo-work-layouthelp = Вставляйте элементы внутрь screen. Изменения видны справа.
gizmo-work-codehelp = Код и карта связаны. Разметка хранится во вкладке «Интерфейс».
gizmo-work-badmap = Проверьте геометрию в коде и вернитесь к карте.
gizmo-work-nomap = У этой игры нет карты. Поле и кнопки меняются во вкладке «Интерфейс».
gizmo-work-cutask = Нажмите ещё раз, чтобы удалить текущий уровень.
gizmo-work-play = Пиксель   /   Проверка игры
gizmo-work-checked = Проверка кода, карт и интерфейса пройдена. Уровней
gizmo-work-nocart = Без картриджа
gizmo-work-empty = Чистый картридж
gizmo-work-recorded = Игра на картридже
gizmo-work-written = Игра записана на картридж
gizmo-work-changed = Картридж сменился. Проверьте содержимое перед записью.
gizmo-work-occupied = Терминал занят другим игроком
gizmo-work-project = Проект
gizmo-work-legacy = Игра
gizmo-work-map = Карта
gizmo-work-nosaves = Здесь пока пусто
gizmo-work-saved = Проект сохранён
gizmo-work-deleted = Проект удалён
gizmo-work-trashask = Нажмите ещё раз, чтобы удалить выбранный проект.
gizmo-work-sync = Обновляю список. Повторите сохранение через секунду.
gizmo-work-overwrite = Проект с таким именем уже есть. Повторите сохранение, чтобы заменить его.
gizmo-studio-worklimit = Лимит проекта в 16 уровней и 32 000 знаков
gizmo-work-rewrite = На картридже уже есть игра. Нажмите «Билд на картридж» ещё раз, чтобы заменить её.
gizmo-work-writing = Идёт запись на картридж
gizmo-studio-quick = Управление
gizmo-studio-pickhint = ЛКМ   Выбрать или рисовать
gizmo-studio-draghelp = ПКМ   Стереть или сдвинуть
gizmo-studio-mousehelp = Колесо   Приблизить к курсору
gizmo-studio-lettershelp = ABC   Подписи на карте

gizmo-work-help = ?

gizmo-studio-layers = Слои карты
gizmo-studio-zones = Зоны
gizmo-work-blackout = Без света   /   Загадка с питанием
gizmo-work-logic = Логика
gizmo-work-actors = Объекты
gizmo-work-terrain = План
gizmo-work-source = Весь код
gizmo-work-logictitle = События и действия   /   :script
gizmo-work-actorstitle = Объекты и параметры   /   :rules
gizmo-work-terraintitle = Геометрия   /   :design
gizmo-work-sourcetitle = Исходник уровня без интерфейса
gizmo-work-logictip = Выберите событие или напишите свой обработчик. Справка в «?»
gizmo-work-actorstip = enemy   имя   здоровье   скорость   урон   дальность   пауза   режим
gizmo-work-terraintip = Удобнее рисовать во вкладке «Карты». Для стены поставьте S.
gizmo-work-sourcetip = Уровень целиком. Разметка хранится в «Интерфейсе».
gizmo-work-logicempty = Выберите событие выше. Добавьте объекты на карте, чтобы задать им поведение.
gizmo-work-addexample = Добавить пример
gizmo-work-newenemy = Враг с параметрами
gizmo-work-newitem = Предмет в рюкзак
gizmo-work-newpanel = Пульт с кнопкой E
gizmo-work-newwall = Стена на клетке S
gizmo-work-newlamp = Цветная лампа
gizmo-work-newzone = Зона с событием
gizmo-work-newtimer = Таймер
gizmo-work-cookbook =
    ВИД СВЕРХУ
    Откройте 2D и «Медная линия». В разрыве перед печью поставьте ленту вправо. Цель заказа 12 партий.
    WASD двигает камеру, Shift ускоряет. Колесо меняет масштаб. Q и E выбирают тип, R поворачивает.
    ЛКМ строит или меняет направление выбранной постройки. ПКМ разбирает её и возвращает стоимость.
    В «Картах» выберите слой. Включите «Сдвиг» и перетащите план. «Старт камеры» запоминает ракурс.
    Три слоя. Рельеф, постройки и груз. Клетка 1,1 слева сверху. Карта до 64 на 64. До 256 построек.
    В «Геометрии» перед :map укажите goods ore rods. Груз 1 станет рудой, груз 2 прутками.
    part forge processor autolathe 12 6 1 2    Имя, роль, рисунок, цена, период в тактах, вход и выход.
    Роли miner, source, belt, split, processor, depot, actor, decor. Вход 0 принимает любой груз.
    Бур работает на руде. Делитель отправляет груз по очереди налево и направо. При заторе груз ждёт.
    До 24 типов и 8 грузов. floor 4 plant заменяет вид травы. Названия рисунков берите из атласа.
    В :units строка forge 7 8 0 ставит печь. Повороты 0 вправо, 1 вниз, 2 влево, 3 вверх.
    on built и on sold сообщают selfx, selfy, selfdir и kind. on delivery даёт batch и product.
    on tap и on untap заменяют стандартные действия ЛКМ и ПКМ. В них доступны selfx и selfy.
    on work drone заменяет обработку объекта. Используйте selfdir, selfvalue, load и координаты.
    До 8 таких вызовов за такт. Остальные ждут очереди. Без скриптов система обрабатывает все активные клетки.
    partat(x,y), floorat(x,y), cargoat(x,y), turnat(x,y), valueat(x,y) читают клетку. За картой вернут -1.
    construct belt 7 8 0, demolish 7 8 и turn 7 8 1 строят, разбирают и поворачивают.
    terrain 3 2 1 задаёт рельеф. Номера 0 пол, 1 руда, 2 вода, 3 скала, 4 трава, 5 дорога.
    putcargo 3 2 1 кладёт груз 1, sendcargo 3 2 0 передаёт его вправо. Груз 0 очищает ячейку.
    moveunit 5 6 0 сдвигает объект вправо. setvalue 5 6 8 хранит число в клетке. focus 8 5 двигает камеру.
    funds 20 добавляет деньги. choose belt выбирает ленту. В HUD есть cash, delivered, buildings, tool, price и rotation.
    ОТРЯД И РАЗВЕДКА
    Создайте «Тихую долину» в разделе 2D. ЛКМ выбирает одного, рамка группу. С Shift добавляйте к выделению. ПКМ задаёт цель.
    В «Геометрии» после part и до :map укажите squad scout medic. Назовите только те типы actor, которыми управляет игрок.
    Добавьте construction on для строительства с зажатой B. В тумане строить нельзя. Без squad действуют обычные клики.
    fog 4 даёт радиус 4 клетки (от 1 до 8). Скалы перекрывают обзор. vision mast добавляет обзор от маяков mast.
    pathto 2 3 15 7 ведёт объект actor из (2,3) в (15,7). halt 2 3 отменяет путь. Период part задаёт время шага.
    pathstate(x,y) даёт 0 в покое, 1 в пути, 2 у цели, -1 при недоступности. Постройки обходят, у занятой цели останавливаются рядом.
    selectedat(x,y), visibleat(x,y), seenat(x,y) проверяют выделение, обзор и разведку. За границей карты ответ -1.
    on select сообщает squadsize, on order даёт orderx и ordery. Для HUD используйте squadsize.
    ЗВУКИ
    В «Коде» найдите звук по части имени, задайте громкость, нажмите «Слушать» и «Вставить».
    sound gun_laser 65    Громкость от 0 до 100. По умолчанию 80. Для переменной используйте sound gun_laser (gain).
    fx_ для эффектов, gun_ для выстрелов, animal_ для животных. Пути к файлам не принимаются.
    КАМПАНИЯ
    В «Объектах» укажите stage lab и title Лаборатория на разных строках. Добавьте global coins для переноса счётчика.
    В «Логике» команда win открывает следующую карту. travel lab ведёт на более позднюю карту с именем lab.
    checkpoint запоминает состояние. На входе в новый уровень игра делает это сама.
    На дисплее «Продолжить» загружает общую точку картриджа. При перезаписи игры точка стирается.
    ending "Побег удался!" завершает игру сразу. Выберите концовку через if.
    ОБЪЕКТЫ 2D
    object king 12 6 boss medibot 180    Имя, клетка, роль, картинка и размер в процентах от 25 до 400.
    enemy king 440 3 10 54 12 hunt    Здоровье, скорость, урон, дальность, пауза в тактах, поведение.
    Роли boss, flier, trap, platform, pet, vehicle, turret и actor. Сесть в транспорт и выйти можно на E.
    В on think king проверьте selfhp, distance, sees и ticks. В on hit king запишите hp = selfhp для полосы в HUD.
    steer king 5 6 ведёт к клетке. jump king 8 задаёт силу прыжка. dash king 20 4 задаёт скорость и число тактов.
    attack king beam 400 20    Тип, дальность и урон. Есть projectile, blast и shockwave. Одна секунда равна 10 тактам.
    shield king 2 даёт защиту на две секунды. summon drone возвращает ранее созданного врага. destroy drone убирает его.
    on touch king срабатывает при касании, on interact king при нажатии E. Пример с двумя финалами есть в «Медибот IX».
    КАК ЗАПРОГРАММИРОВАТЬ УРОВЕНЬ
    В «Объектах» задайте имя и положение. В «Логике» выберите событие и нажмите «Добавить пример».
    На сетке отсчёт от 1 слева сверху. В комнатах нужны координаты мира. Ширина клетки 64.
    put bot 4 3 guard crew_security    Охранник в клетке 4, 3. Последнее слово задаёт спрайт.
    enemy bot 100 4 7 260 12 hunt    Здоровье, скорость, урон, дальность, пауза в тактах, поведение.
    Здоровье 1..500, скорость 0..12, урон 0..100, дальность 1..900, пауза 1..100.
    on think bot    Решение врага каждый такт. В обработчике есть selfhp, sees, distance, selfx, selfy, playerx, playery.
    behave bot hunt    Преследовать. guard стоит, passive ждёт, flee убегает, patrol ходит туда и обратно.
    steer bot 6 3    Идти к точке по прямой. В платформере бот движется по своей площадке.
    speed bot 4    Задайте скорость. power меняет урон, reach дальность, delay паузу.
    on hit bot    После попадания. on death bot сработает при гибели. Каждый обработчик завершается end.
    put cell 3 3 item battery    События on pickup cell и on use cell. Команда take cell расходует предмет.
    put panel 5 3 button terminal    При нажатии E рядом с пультом сработает on interact panel.
    wall seal 7 3    Ставьте на S или D. В комнатах укажите точку в секторе двери.
    on hit seal и on interact seal    Задайте реакцию на выстрел и кнопку E. Команды open seal и close seal меняют проход.
    lamp desk 4 3 192 85 mint    Точка, радиус 16..512, яркость 0..100, цвет mint, red, blue, amber или white.
    light desk 40    Изменить лампу. light all 20 задаёт фоновый свет. На уровне до 6 ламп.
    В примере «Без света» подберите батарею, включите пульт и выстрелите в стену перед ним.
    В «Логике» доступны функции, структуры, enum, словари, множества, for, state, goto, emit, after, try и catch.
    Впишите import tactics, затем блок :lib tactics с функциями. Закройте его строкой :endlib.
    В одном сценарии до 12 библиотек. Глубина импорта до 5. Файлы чужих аккаунтов недоступны.
    on press right срабатывает при нажатии, held right проверяет удержание. На карте можно использовать act, use, sl, sr, run и torch.
gizmo-work-badlib = Проверьте имя и содержимое библиотеки, import и :endlib
gizmo-work-newlib = Библиотека с функцией

gizmo-campaign-route = Укажи номер или имя следующего по порядку либо более позднего уровня
gizmo-audio-invalid = Выбери идентификатор звука из атласа
gizmo-work-sounds = Звуки
gizmo-work-gain = Громкость от 0 до 100
gizmo-work-listen = Слушать
gizmo-work-noaudio = Нет звуков
gizmo-work-newgame = Новая игра
gizmo-work-continue = Продолжить

gizmo-work-king = Медибот IX
gizmo-work-king-hint = Два уровня, два финала. Бегите вправо, прыгайте через волны и стреляйте пробелом.

gizmo-work-scouts = Тихая долина   /   Разведка
gizmo-work-scouts-hint = Выделите инженеров рамкой и отправьте их к генератору правой кнопкой мыши. Скалы скрывают путь.
gizmo-top-selected = Выбрано бойцов { $count }
gizmo-top-squadkeys = ЛКМ выделить   Shift добавить   ПКМ идти   WASD камера
gizmo-top-no-path = Прохода нет
gizmo-work-factory = Медная линия   /   Фабрика
gizmo-work-factory-hint = 2D сверху. Поставьте ленту в разрыв перед печью. R поворачивает, WASD двигает камеру, ПКМ сносит.
gizmo-work-topblank = Вид сверху   /   Новая карта
gizmo-work-topblank-hint = Три слоя, камера и строительство. Правила построек меняются в коде.
gizmo-work-ground = Рельеф
gizmo-work-structures = Постройки
gizmo-work-cargo = Груз
gizmo-work-rotate = Поворот
gizmo-work-pan = Сдвиг
gizmo-work-isolate = Один слой
gizmo-work-floor0 = Пол
gizmo-work-floor1 = Руда
gizmo-work-floor2 = Вода
gizmo-work-floor3 = Скала
gizmo-work-floor4 = Трава
gizmo-work-floor5 = Дорога
gizmo-work-resize = Размер
gizmo-work-backstep = Отменить
gizmo-work-forwardstep = Вернуть
gizmo-work-minus = -
gizmo-work-plus = +
gizmo-work-camstart = Старт камеры
gizmo-work-topbad = Проверьте размер 3..64 и слой. Для бура нужна руда. Для обрезки очистите край.
gizmo-work-tophint = ЛКМ рисует, ПКМ стирает. Колесо меняет масштаб. Включите «Сдвиг», чтобы перетащить карту.
gizmo-arcade-top = Вид сверху
gizmo-top-poor = Не хватает денег
gizmo-top-blocked = Здесь нельзя строить
gizmo-top-keys = WASD камера   R поворот   Q/E выбор   ЛКМ строить   ПКМ снос

gizmo-work-topcode = В «Геометрии» меняйте part и goods. В «Логике» задайте on work и on delivery.
