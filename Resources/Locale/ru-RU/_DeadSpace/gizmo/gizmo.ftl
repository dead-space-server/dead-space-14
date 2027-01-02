job-name-tech-engineer = Робототехник
job-description-tech-engineer = Собирайте роботов и дронов, паяйте платы и пишите программы для гизмосов. Чините технику и удаляйте вирусы.
JobTechEngineer = Робототехник

stack-gizmo-solder = припой

gizmo-slot-board = Плата
gizmo-slot-iron = Паяльник
gizmo-slot-disk = Диск
gizmo-slot-game = Картридж игры

## Детали

gizmo-part-battery = Батарея
gizmo-part-processor = Микроконтроллер
gizmo-part-button = Кнопка
gizmo-part-sensor = Датчик движения
gizmo-part-microphone = Микрофон
gizmo-part-light = Светодиод
gizmo-part-speaker = Динамик
gizmo-part-display = Экранчик
gizmo-part-motor = Сервопривод
gizmo-part-shocker = Электрошок
gizmo-part-heater = Нагреватель
gizmo-part-flasher = Вспышка
gizmo-part-charge = Заряд

gizmo-role-battery = питание
gizmo-role-processor = процессор
gizmo-role-button = кнопка
gizmo-role-sensor = датчик
gizmo-role-microphone = микрофон
gizmo-role-light = свет
gizmo-role-speaker = динамик
gizmo-role-display = экран
gizmo-role-motor = мотор
gizmo-role-shocker = электрошок
gizmo-role-heater = нагрев
gizmo-role-flasher = вспышка
gizmo-role-charge = заряд

## Язык

gizmo-script-eof = конец программы
gizmo-script-error-string = Строка не закрыта кавычкой.
gizmo-script-error-symbol = Непонятный символ «{ $symbol }».
gizmo-script-error-too-long = Программа слишком длинная.
gizmo-script-error-expected = Ожидалось «{ $expected }», а встретилось «{ $found }».
gizmo-script-error-name = Ожидалось имя, а встретилось «{ $found }».
gizmo-script-error-no-part = Детали «{ $part }» нет на плате или она не подключена к процессору.
gizmo-script-error-picture = Картинки «{ $picture }» нет в списке.
gizmo-script-error-wrong-part = Деталь «{ $part }» не умеет этого.
gizmo-script-error-event = Неизвестное событие «{ $found }».
gizmo-script-error-depth = Слишком глубокая вложенность.
gizmo-script-error-statement = Здесь должна быть команда, а встретилось «{ $found }».
gizmo-script-error-drive = Неизвестный режим движения «{ $found }».
gizmo-script-error-expression = Ожидалось значение, а встретилось «{ $found }».
gizmo-script-error-number = Неверное число «{ $found }».
gizmo-script-error-function = Неизвестная функция «{ $found }».
gizmo-script-error-budget = Процессор перегружен: слишком много действий за одно событие.
gizmo-script-error-loop = Цикл оборван после { $max } кругов.
gizmo-script-error-break = break стоит вне цикла.
gizmo-script-error-variables = Закончилась память под переменные.

## Сбой оборудования

machine-malfunction-blocked = Экран мигает и гаснет. Машина сломана.
machine-malfunction-examine = [color=orange]Из корпуса летят искры. Машина неисправна, нужен мультитул.[/color]
machine-malfunction-repaired = Машина снова работает.
station-event-machine-malfunction-announcement = Внимание: зафиксирован скачок напряжения в сети станции. Часть оборудования вышла из строя. Инженерам и робототехникам необходимо провести ремонт.

## Монтажный стол

gizmo-workbench-title = Монтажный стол
gizmo-workbench-full = В столе больше нет места.
gizmo-workbench-stored = Вы кладёте { $item } в стол.
gizmo-workbench-saved = Разводка сохранена на плату.
gizmo-workbench-no-iron = Вставьте паяльник.
gizmo-workbench-missing-part = Не хватает детали: { $part }.
gizmo-workbench-no-solder = Нужно { $count } ед. припоя.
gizmo-workbench-soldered = Все детали запаяны.
gizmo-workbench-soldered-cold = Детали запаяны, но холодных паек: { $count }.
gizmo-workbench-eject-board = Достать плату
gizmo-workbench-eject-iron = Достать паяльник
gizmo-workbench-eject-parts = Выгрузить детали
gizmo-workbench-save = Сохранить разводку
gizmo-workbench-wipe = Стереть разводку
gizmo-workbench-no-board = Вставьте заготовку платы.
gizmo-workbench-status = Плата  { $stage }     Паяльник  { $iron }     Припой  { $solder }
gizmo-yes = есть
gizmo-no = нет

gizmo-layout-error-none = Всё в порядке.
gizmo-layout-error-outofbounds = Что-то вышло за край платы.
gizmo-layout-error-partoverlap = Детали наезжают друг на друга.
gizmo-layout-error-unknownpart = Неизвестная деталь.
gizmo-layout-error-duplicatename = Имена деталей повторяются.
gizmo-layout-error-tracetoolong = Дорожка должна идти от точки к соседней точке.
gizmo-layout-error-tracethroughpart = На верхнем слое дорожка не может идти под корпусом детали.
gizmo-layout-error-tracecrossing = Дорожки пересекаются крест-накрест.
gizmo-layout-error-copperbudget = На плате закончилась медь.
gizmo-layout-error-toomanyparts = На плату не влезет столько деталей.
gizmo-layout-error-invalidrotation = Недопустимый угол поворота детали.

gizmo-stage-blank = чистая
gizmo-stage-drawn = разведена
gizmo-stage-soldering = пайка
gizmo-stage-soldered = запаяна
gizmo-stage-burnt = сгорела

gizmo-tool-trace = Дорожка
gizmo-tool-via = Переход
gizmo-tool-erase = Ластик
gizmo-tool-place = Деталь
gizmo-tool-move = Двигать
gizmo-tool-rotate = Поворот
gizmo-tool-undo = Отменить
gizmo-tool-clear = Очистить
gizmo-tool-hint = { $rotate } - поворот   ПКМ - удалить
gizmo-board-zoom-hint = Колесо - масштаб   СКМ - сдвиг
gizmo-warn-rotated-wired-part = У детали { $part } сместились подключённые контакты. Дорожки остались на месте. Проверьте соединения.
gizmo-layer-top = Слой: верх
gizmo-layer-bottom = Слой: низ

gizmo-warnings = ПРОВЕРКА ПЛАТЫ
gizmo-warn-unsaved = Разводка не сохранена.
gizmo-warn-unpowered = { $part } без питания.
gizmo-warn-unlinked = { $part } ни к чему не подключена.
gizmo-warn-will-not-link = { $part } без связи с процессором.
gizmo-warn-no-battery = Нет батареи.
gizmo-warn-no-processor = Нет процессора: сработают только прямые связи.
gizmo-warn-ok = Схема выглядит рабочей.
gizmo-copper = Медь  { $used } / { $max }     Детали  { $parts } / { $maxParts }
gizmo-palette = ДЕТАЛИ
gizmo-palette-tip = { $name } · на плате { $used }

gizmo-solder-start = Начать пайку
gizmo-solder-strike = Паять!
gizmo-solder-finish = Закончить пайку
gizmo-solder-info = ЛКМ · греть ножку
gizmo-solder-progress = { $done } / { $total }
gizmo-solder-perfect = Идеально!
gizmo-solder-good = Неплохо
gizmo-solder-cold = Холодная пайка
gizmo-solder-hot = Перегрев



## Терминал

gizmo-terminal-title = Терминал программирования
gizmo-terminal-hacked-banner = ⚠ ПРОТОКОЛЫ БЕЗОПАСНОСТИ ОТКЛЮЧЕНЫ ⚠
gizmo-terminal-eject-board = Достать плату
gizmo-terminal-parts = Детали платы:
gizmo-terminal-part = { $name } - { $role } ({ $linked })
gizmo-terminal-linked = подключена
gizmo-terminal-unlinked = не подключена
gizmo-terminal-link-ok = подключена
gizmo-terminal-link-cold = холодная пайка
gizmo-terminal-link-short = короткое замыкание
gizmo-terminal-link-unpowered = нет питания
gizmo-terminal-link-missing = нет дорожки до процессора
gizmo-terminal-short = Короткое замыкание. Проверьте дорожки питания.
gizmo-terminal-errors = Ошибки:
gizmo-terminal-tab-blocks = Блоки
gizmo-terminal-tab-code = Код
gizmo-terminal-tab-disks = Диски
gizmo-terminal-upload-blocks = Прошить блоками
gizmo-terminal-upload-code = Прошить кодом
gizmo-terminal-from-blocks = Взять код из блоков
gizmo-terminal-code-locked = Редактор кода закрыт. Вскройте панель терминала отвёрткой.
gizmo-terminal-no-board = Вставьте запаянную плату.
gizmo-terminal-status = Плата: { $stage }. Панель: { $panel }.
gizmo-terminal-panel-state-open = вскрыта
gizmo-terminal-panel-state-closed = закрыта
gizmo-terminal-panel-open = Вы вскрываете сервисную панель терминала.
gizmo-terminal-panel-closed = Вы закрываете сервисную панель.
gizmo-terminal-examine-panel = Сервисная панель снята.
gizmo-terminal-no-processor = На плате нет запитанного процессора.
gizmo-terminal-safety = Протокол безопасности: программа управляет опасной деталью.
gizmo-terminal-uploaded = Прошивка загружена.
gizmo-terminal-failed = Ошибка прошивки.
gizmo-terminal-no-disk = Диск не вставлен.
gizmo-terminal-disk = На диске: { $kind }.
gizmo-terminal-write-antivirus = Записать антивирус
gizmo-terminal-write-anti-virusspider = Собрать антивирус «Паук»
gizmo-terminal-write-anti-virusglitch = Собрать антивирус «Глитч»
gizmo-terminal-write-anti-virusadware = Собрать антивирус «Блокировщик»
gizmo-terminal-write-virusspider = Записать вирус «Паук»
gizmo-terminal-write-virusglitch = Записать вирус «Глитч»
gizmo-terminal-write-virusadware = Записать вирус «Блокировщик»
gizmo-terminal-eject-disk = Достать диск

gizmo-terminal-help =
    help parts   help button1   help save   help git   help bench   help siren   help multitool
    :help editor   :help functions   :help examples   :help robots   :help radio
    write деталь "поле" значение · out деталь "команда"
    on change деталь · новое значение в value. on enter / leave · предмет в зоне датчика.
    out arm1 "grab" / "drop" / "insert" / "take" / "north" / "east" / "south" / "west"
    on grabbed / released / rotated / failed arm1 · завершение операции
    out belt1 "forward" / "reverse" / "stop" · управление конвейером
    write mem1 "ключ" значение · read(mem1, "ключ")
    on point pointer1 · target pointed · read(pointer1, "name")
    write com1 "channel" "Engineering" · send com1 "Готово" · on signal com1
    write radio1 "to" адрес · read(radio1, "sender") · write light1 "color" "#00ff88"
    write atmos1 "low" 70 · write atmos1 "high" 90 · on change atmos1
    Для логики соединяйте выход q со входом a или b. У мультиплексора есть вход sel.
    ▸ [bold]ГизмоСкрипт[/bold]
    Программа - набор обработчиков событий:
    ▸ [color=#9cffb0]on press button1[/color] ... [color=#9cffb0]end[/color]

    ▸ [bold]События[/bold]
    start - при включении
    tick - раз в секунду
    press <кнопка> - нажатие
    sense <датчик> - кто-то рядом
    hear <микрофон> - услышал речь, текст в heard
    timer <имя> - сработал таймер
    scan - сканер получил цель, имя в scanned
    signal <радио|модуль|порт> - пришёл сигнал, текст в signal
    type <клавиатура> - набран текст, он в typed

    ▸ [bold]Команды[/bold]
    x = выражение
    if условие then ... elif ... then ... else ... end
    while условие ... end, repeat число ... end, break. Цикл обрывается после 64 кругов.
    out <деталь> значение - свет, опасные детали
    say <динамик> "текст"
    write tts1 "voice" "female" · female|male|robot · say tts1 "OK"
    write gps1 "save" 1 · write gps1 "point" 2 · drive motor1 patrol
    write gps1 "grid:1" vector(12.5, 5.5) · :help gps
    write motor1 "seat" "bed" · :help seat
    show <экран> значение
    beep <динамик>
    timer <имя> секунды
    drive <мотор> stop|wander|follow|flee|home|selected|beacon|patrol|attack
    stop - выйти из обработчика
    send <радио|модуль> текст, tune <радио> частота
    pulse <порт> - сигнал устройствам станции
    play <синтезатор> "beep|ding|buzz|alarm|honk|chime|click|boop"
    point <указка>, pull <захват>, release <захват>
    target nearest|holder|none|critical|first|next|operator|pointed - выбрать цель
    door open|close|toggle|bolt|unbolt - шлюзовой модуль
    dispense - выдача из хранилища
    fire - оружейный корпус, только после взлома

    ▸ [bold]Выражения[/bold]
    + - * / %, == != < > <= >=, and or not
    in(деталь), rand(1, 6), time(), abs(), round(), min(), max()
    read(датчик) и read(датчик, "поле"): gps x/y, здоровье alive/crit/dead/brute/burn/name, атмос pressure/temp/oxygen/plasma, реагенты list или id, ID name/job/access:Medical, пеленгатор distance, обзор names, USB name
    floor, ceil, sqrt, sin, cos, atan2
    строки: len, upper, lower, contains, replace, sub, num, str, split
    списки через запятую: count, item, push, find
    bin, hex, fromhex
    Текст в кавычках складывается через +.
    # - комментарий

    ▸ [bold]Пример: будильник[/bold]
    on press button1
      timer wake 60
      show display1 "Будильник: 60 с"
    end
    on timer wake
      beep speaker1
      say speaker1 "Подъём!"
    end

## Блоки

gizmo-block-event = Когда
gizmo-block-set = Задать
gizmo-block-add = Прибавить
gizmo-block-if = Если
gizmo-block-else = Иначе
gizmo-block-out = Вывод
gizmo-block-toggle = Переключить
gizmo-block-say = Сказать
gizmo-block-show = Показать
gizmo-block-beep = Пискнуть
gizmo-block-timer = Таймер
gizmo-block-drive = Ехать
gizmo-block-stop = Стоп
gizmo-block-then = то
gizmo-block-preview = Код, который получится:
gizmo-block-default-text = Привет!
gizmo-block-hint-name = имя
gizmo-block-hint-operand = 1, x, "текст", in(деталь)
gizmo-block-hint-text = текст
gizmo-block-hint-seconds = секунды

gizmo-event-start = включение
gizmo-event-tick = каждую секунду
gizmo-event-press = нажатие
gizmo-event-sense = движение рядом
gizmo-event-hear = услышал речь
gizmo-event-timer = таймер

gizmo-drive-stop = стоять
gizmo-drive-wander = бродить
gizmo-drive-follow = следовать
gizmo-drive-flee = убегать
gizmo-drive-home = домой
gizmo-drive-attack = атаковать

gizmo-template-pick = Шаблоны…
gizmo-template-flashlight = Фонарик
gizmo-template-alarm = Будильник
gizmo-template-guard = Сторож
gizmo-template-companion = Робот-спутник
gizmo-template-alarm-set = Заведён на минуту
gizmo-template-alarm-ring = Подъём!

## Гизмосы

gizmo-short-circuit = Хлопок, искры и запах гари! Короткое замыкание сожгло плату.
gizmo-case-no-board = В шасси нет платы.
gizmo-case-fits = Плата до { $max } деталей.
gizmo-case-board-big = Плата на { $board } деталей сюда не влезет. Этот корпус берёт до { $max }.
gizmo-case-display = На экранчике: [color=#9cffb0]{ $text }[/color]
gizmo-case-deploy-hint = Вставьте плату и используйте в руке, чтобы развернуть робота.
gizmo-case-empty = Корпус пуст.
gizmo-case-dead = Плата вставлена, но гизмос не подаёт признаков жизни.
gizmo-case-running = Гизмос работает.
gizmo-case-no-program = Гизмос включён, но процессор не прошит.
gizmo-robot-fold = Сложить робота
gizmo-robot-attack = Робот бьёт { $target }!
gizmo-press = Щёлк.
gizmo-press-nothing = Нажимать нечего.
gizmo-runtime-error = Ошибка в строке { $line }: { $message }
gizmo-runtime-halted = Процессор завис.

gizmo-board-stage-blank = Плата чистая.
gizmo-board-stage-drawn = Разводка готова. Нажмите «К пайке» на монтажном столе.
gizmo-board-stage-soldering = Плата на пайке. Завершите работу на монтажном столе.
gizmo-board-stage-soldered = Детали запаяны.
gizmo-board-stage-burnt = [color=red]Плата сгорела.[/color]
gizmo-board-programmed = В процессор залита прошивка.
gizmo-board-unlocked = [color=red]На плате стоит прошивка без протоколов безопасности.[/color]

## Вирусы

gizmo-disk-empty = Диск пуст.
gizmo-disk-kind-empty = пусто
gizmo-disk-kind-antivirus = антивирус
gizmo-disk-kind-antivirusspider = антивирус «Паук»
gizmo-disk-kind-antivirusglitch = антивирус «Глитч»
gizmo-disk-kind-antivirusadware = антивирус «Блокировщик»
gizmo-disk-kind-virusspider = вирус «Паук»
gizmo-disk-kind-virusglitch = вирус «Глитч»
gizmo-disk-kind-virusadware = вирус «Блокировщик»
gizmo-antivirus-cured = Антивирус вычистил заразу.
gizmo-antivirus-clean = Вирусов не найдено. Защита установлена.
gizmo-antivirus-wrong = Этот антивирус бьёт другой вирус.
gizmo-antivirus-title = Сборка антивируса
gizmo-antivirus-spider = Поймайте паука ещё { $left } раз.
gizmo-antivirus-spider-bug = паук
gizmo-antivirus-glitch = Нажмите кнопку, где текст не сломан.
gizmo-antivirus-adware = Закройте окна. Крестик убегает. Осталось: { $left }.
gizmo-antivirus-adware-text = Сигнатура почти собрана. Не дайте окну убежать.
gizmo-virus-installed = Вирус установлен.
gizmo-virus-blocked = Защита отбила установку.
gizmo-virus-examine = [color=#ff2fd2]По экрану бегут странные полосы.[/color]

gizmo-adware-ransom-title = ВАШИ ФАЙЛЫ ЗАШИФРОВАНЫ
gizmo-adware-ransom-text = Переведите 500 кредитов на счёт «НТ_НЕ_ВИРУС».
    Иначе протоколы станции будут удалены.
gizmo-adware-title-1 = ВЫ ВЫИГРАЛИ!
gizmo-adware-text-1 = Вы миллионный пользователь терминала!
    Нажмите, чтобы получить приз.
gizmo-adware-title-2 = Обновление системы
gizmo-adware-text-2 = Установка обновления 1 из 9999...
    Не выключайте машину.
gizmo-adware-title-3 = Горячие унатхи рядом
gizmo-adware-text-3 = Они уже в вашем отделе.
    Всего в 3 тайлах от вас!
gizmo-adware-title-4 = Антивирус НТ
gizmo-adware-text-4 = Обнаружено 413 угроз!
    Купите полную версию.
gizmo-adware-title-5 = Срочно!
gizmo-adware-text-5 = Ваш скафандр устарел.
    Обновите кровь до версии 2.0.
gizmo-adware-title-6 = Космо-казино
gizmo-adware-text-6 = Удвойте зарплату за один спин!
    Капитан уже играет.

## Расширение: датчики, связь, действия, корпуса

gizmo-part-gps = GPS
gizmo-part-health-scanner = Анализатор здоровья
gizmo-part-atmos-sensor = Атмосферный датчик
gizmo-part-reagent-scanner = Сканер реагентов
gizmo-part-material-scanner = Сканер материалов
gizmo-part-species-scanner = Биометрия
gizmo-part-id-reader = Считыватель ID
gizmo-pda-title = Гизмосы
gizmo-pda-empty = Нет доступных приложений в радиусе 10 тайлов.
gizmo-pda-refresh = Обновить список
gizmo-pda-installed = Приложение «Гизмосы» установлено на КПК.
gizmo-pda-full = Не удалось установить «Гизмосы». Проверьте свободное место на КПК.
gizmo-pair-ok = { CAPITALIZE($device) } теперь связан с устройством «{ $target }».
gizmo-pair-clear = Разорвать связь Wi-Fi
gizmo-pair-cleared = Привязка Wi-Fi снята.
gizmo-pilot-help = Клик для управления · WASD · мышь · E Q F · 1-4 · пробел · Esc для выхода
gizmo-camera-off = НЕТ ВИДЕО
gizmo-pilot-off = УПРАВЛЕНИЕ НЕДОСТУПНО
gizmo-pilot-idle = ГОТОВ К УПРАВЛЕНИЮ
gizmo-pilot-active = УПРАВЛЕНИЕ АКТИВНО
gizmo-part-direction = Пеленгатор
gizmo-part-view-sensor = Оптический датчик
gizmo-part-radio = Радио
gizmo-part-wireless = Беспроводной модуль
gizmo-part-keyboard = Клавиатура
gizmo-part-station-link = Порт станции
gizmo-part-laser-pointer = Лазерная указка
gizmo-part-sound-bank = Синтезатор звуков
gizmo-part-puller = Захват
gizmo-part-recorder = Запись звука
gizmo-part-remote-camera = Камера
gizmo-part-mmi = Интерфейс MMI
gizmo-part-usb = USB-разъём

gizmo-role-gps = координаты
gizmo-role-healthscanner = здоровье
gizmo-role-atmossensor = атмосфера
gizmo-role-reagentscanner = реагенты
gizmo-role-materialscanner = материалы
gizmo-role-speciesscanner = вид
gizmo-role-idreader = ID-карта
gizmo-role-direction = направление
gizmo-role-viewsensor = обзор
gizmo-role-radio = радио
gizmo-role-wireless = беспроводная связь
gizmo-role-keyboard = клавиатура
gizmo-role-stationlink = порт станции
gizmo-role-laserpointer = указка
gizmo-role-soundbank = звуки
gizmo-role-puller = захват
gizmo-role-remotecamera = камера
gizmo-role-mmi = MMI
gizmo-role-usb = USB

gizmo-script-error-word = Ожидалось одно из: { $options }, а встретилось «{ $found }».

gizmo-event-scan = скан цели
gizmo-event-signal = приём сигнала
gizmo-event-type = ввод с клавиатуры

gizmo-block-send = Отправить
gizmo-block-tune = Частота
gizmo-block-pulse = Импульс
gizmo-block-play = Звук
gizmo-block-point = Указать
gizmo-block-pull = Тянуть
gizmo-block-release = Отпустить
gizmo-block-target = Цель
gizmo-block-door = Дверь
gizmo-block-dispense = Выдать
gizmo-block-fire = Огонь
gizmo-block-hint-frequency = 1000-1600

gizmo-sound-beep = писк
gizmo-sound-ding = звонок
gizmo-sound-buzz = зуммер
gizmo-sound-alarm = сирена
gizmo-sound-honk = гудок
gizmo-sound-chime = колокольчик
gizmo-sound-click = щелчок
gizmo-sound-boop = бип

gizmo-door-open = открыть
gizmo-door-close = закрыть
gizmo-door-toggle = переключить
gizmo-door-bolt = заболтировать
gizmo-door-unbolt = разболтировать

gizmo-target-nearest = ближайший
gizmo-target-holder = держащий
gizmo-target-none = сбросить

gizmo-slot-mmi = MMI
gizmo-mmi-no-interface = На плате нет запитанного интерфейса MMI.
gizmo-airlock-linked = Модуль связан с { $door }.
gizmo-scanner-scanned = Отсканировано: { $target }.
gizmo-keyboard-title = Клавиатура гизмоса
gizmo-keyboard-prompt = Текст
gizmo-laser-dot = На { $target } пляшет красная точка.
gizmo-press-verb = Нажать { $button }
gizmo-belt-press = Нажать

signal-port-name-gizmo-pulse = Импульс гизмоса
signal-port-description-gizmo-pulse = Срабатывает по команде pulse.
signal-port-name-gizmo-trigger = Вход гизмоса
signal-port-description-gizmo-trigger = Запускает событие signal на порту станции.

gizmo-terminal-tab-game = Игра
gizmo-game-program-name = Гизмо-игра
gizmo-game-test = Проверить
gizmo-game-write = Записать на картридж
gizmo-game-eject = Достать картридж
gizmo-game-no-cart = Вставьте картридж гизмо-игры.
gizmo-game-ready = Картридж в терминале. Можно проверять и записывать.
gizmo-game-running = Игра запущена. Стрелки двигают, ЛКМ - действие.
gizmo-game-written = Игра записана на картридж.
gizmo-game-too-long = Программа длиннее { $max } символов.
gizmo-game-win = Победа
gizmo-game-lose = Конец
gizmo-game-help = Поле 160 на 160. Картинку вставляют кнопкой справа, своё загружать нельзя. on start, on tick, on press left. sprite имя x y картинка. move, place, hide, reveal, label, score, beep, win, lose. if held left then ... end. while и repeat, не больше 64 кругов. hit(a, b), x(имя), y(имя).
gizmo-game-sprite-apple = Яблоко
gizmo-game-sprite-banana = Банан
gizmo-game-sprite-orange = Апельсин
gizmo-game-sprite-lemon = Лимон
gizmo-game-sprite-melon = Арбуз
gizmo-game-sprite-tomato = Помидор
gizmo-game-sprite-berries = Ягоды
gizmo-game-sprite-hamster = Хомяк
gizmo-game-sprite-pipe = Труба

gizmo-os-booted = Оболочка готова. Команды: wiki, help, motd, hub, edit, blocks, play, disk.
gizmo-os-booting = Ещё грузится.
gizmo-os-not-found = Нет такой команды.
gizmo-os-editor = Справка по гизмосам в :wiki. Ввод через i, выход через Esc. :hub открывает проекты, :nuggets библиотеки, :make проверяет код.
gizmo-os-help = help   help parts   help save   help git   help bench   help siren   help robots   help functions   edit   hub   nuggets   blocks   play   disk
gizmo-os-launched = Запущено { $name }. Тег сверху только переключает уже открытое.
gizmo-os-tag-empty = Тег { $tag } пуст. В оболочке набери { $name }.
gizmo-os-empty = Файлов нет.
gizmo-os-saved = Записан { $name }.
gizmo-os-loaded = Загружен { $name }.
gizmo-os-missing = Нет файла { $name }.
gizmo-os-removed = Удалён { $name }.
gizmo-os-full = Места на восемь файлов.
gizmo-os-bad-name = Имя или текст не подошли.
gizmo-os-clean = Ошибок нет.
gizmo-os-auth-open = auth open
gizmo-os-auth-step = auth { $step }/{ $total }

gizmo-solder-heat = ПКМ в зелёной зоне
gizmo-solder-feed = Зелёный · отпустить ЛКМ
gizmo-block-write = Записать
gizmo-drive-selected = к цели
gizmo-drive-beacon = к маяку
gizmo-target-critical = в критическом состоянии
gizmo-target-first = первый
gizmo-target-next = следующий
gizmo-target-operator = оператор
gizmo-slot-in = Источник
gizmo-slot-out = Приёмник
gizmo-slot-aux = Кассета
gizmo-event-change = изменение
gizmo-event-enter = вход
gizmo-event-leave = выход
gizmo-event-grabbed = захвачено
gizmo-event-released = отпущено
gizmo-event-rotated = повёрнут
gizmo-event-failed = ошибка
gizmo-event-arrive = прибытие
gizmo-event-lost = потеря цели
gizmo-event-ready = готово
gizmo-event-pilot = пилот
gizmo-event-touch = касание
gizmo-part-illuminance = датчик освещения
gizmo-role-illuminance = датчик освещения
gizmo-part-acoustic = акустический датчик
gizmo-role-acoustic = акустический датчик
gizmo-part-accelerometer = акселерометр
gizmo-role-accelerometer = акселерометр
gizmo-part-gyroscope = гироскоп
gizmo-role-gyroscope = гироскоп
gizmo-part-dosimeter = дозиметр
gizmo-role-dosimeter = дозиметр
gizmo-part-liquidsensor = датчик жидкости
gizmo-role-liquidsensor = датчик жидкости
gizmo-part-empsensor = датчик ЭМИ
gizmo-role-empsensor = датчик ЭМИ
gizmo-part-energy = анализатор питания
gizmo-role-energy = анализатор питания
gizmo-part-floorsensor = датчик поверхности
gizmo-role-floorsensor = датчик поверхности
gizmo-part-metaldetector = металлодетектор
gizmo-role-metaldetector = металлодетектор
gizmo-part-itemscanner = сканер предметов
gizmo-role-itemscanner = сканер предметов
gizmo-part-touch = контактная площадка
gizmo-role-touch = контактная площадка
gizmo-part-rangefinder = дальномер
gizmo-role-rangefinder = дальномер
gizmo-part-diagnostics = диагностический модуль
gizmo-role-diagnostics = диагностический модуль
gizmo-part-pressureplate = нажимная пластина
gizmo-role-pressureplate = нажимная пластина
gizmo-part-contents = сканер содержимого
gizmo-role-contents = сканер содержимого
gizmo-part-presence = датчик пересечения
gizmo-role-presence = датчик пересечения
gizmo-part-magnet = электромагнит
gizmo-role-magnet = электромагнит
gizmo-part-arm = контроллер манипулятора
gizmo-role-arm = контроллер манипулятора
gizmo-part-pump = перистальтическая помпа
gizmo-role-pump = перистальтическая помпа
gizmo-part-sprinkler = распылитель
gizmo-role-sprinkler = распылитель
gizmo-part-doser = дозатор
gizmo-role-doser = дозатор
gizmo-part-vacuum = вакуумный сборщик
gizmo-role-vacuum = вакуумный сборщик
gizmo-part-pusher = толкатель
gizmo-role-pusher = толкатель
gizmo-part-latch = электронный замок
gizmo-role-latch = электронный замок
gizmo-part-relay = реле питания
gizmo-role-relay = реле питания
gizmo-part-rotor = поворотный привод
gizmo-role-rotor = поворотный привод
gizmo-part-printer = термопринтер
gizmo-role-printer = термопринтер
gizmo-part-projector = голографический проектор
gizmo-role-projector = голографический проектор
gizmo-part-collector = сборщик жидкости
gizmo-role-collector = сборщик жидкости
gizmo-part-fuse = предохранитель
gizmo-role-fuse = предохранитель
gizmo-part-intake = приёмник предметов
gizmo-role-intake = приёмник предметов
gizmo-part-ejector = механизм выдачи
gizmo-role-ejector = механизм выдачи
gizmo-part-sorter = сортировщик
gizmo-role-sorter = сортировщик
gizmo-part-counter = счётчик предметов
gizmo-role-counter = счётчик предметов
gizmo-part-barcode = считыватель меток
gizmo-role-barcode = считыватель меток
gizmo-part-marker = маркиратор
gizmo-role-marker = маркиратор
gizmo-part-eeprom = энергонезависимая память
gizmo-role-eeprom = энергонезависимая память
gizmo-part-ram = оперативная память
gizmo-role-ram = оперативная память
gizmo-part-clock = часы станции
gizmo-role-clock = часы станции
gizmo-part-logger = журнал событий
gizmo-role-logger = журнал событий
gizmo-part-disk = дисковод
gizmo-role-disk = дисковод
gizmo-part-oscillator = генератор импульсов
gizmo-role-oscillator = генератор импульсов
gizmo-part-mux = мультиплексор
gizmo-role-mux = мультиплексор
gizmo-part-adc = пороговый преобразователь
gizmo-role-adc = пороговый преобразователь
gizmo-part-andgate = элемент И
gizmo-role-andgate = элемент И
gizmo-part-orgate = элемент ИЛИ
gizmo-role-orgate = элемент ИЛИ
gizmo-part-notgate = инвертор
gizmo-role-notgate = инвертор
gizmo-part-xorgate = исключающее ИЛИ
gizmo-role-xorgate = исключающее ИЛИ
gizmo-part-nandgate = элемент И-НЕ
gizmo-role-nandgate = элемент И-НЕ
gizmo-part-flipflop = триггер
gizmo-role-flipflop = триггер
gizmo-part-pulsecounter = счётчик импульсов
gizmo-role-pulsecounter = счётчик импульсов
gizmo-part-delay = линия задержки
gizmo-role-delay = линия задержки
gizmo-part-doorcontrol = контроллер двери
gizmo-role-doorcontrol = контроллер двери
gizmo-part-conveyor = контроллер ленты
gizmo-role-conveyor = контроллер ленты
gizmo-part-machine = интерфейс оборудования
gizmo-role-machine = интерфейс оборудования
gizmo-part-stackcontrol = разделитель стопок
gizmo-role-stackcontrol = разделитель стопок
gizmo-part-hud = видеоконтроллер
gizmo-role-hud = видеоконтроллер
gizmo-part-peripheral = интерфейс периферии
gizmo-role-peripheral = интерфейс периферии
gizmo-channel-b = Канал B
gizmo-channel-c = Канал C
gizmo-channel-d = Канал D
gizmo-channel-forward = Канал Forward
gizmo-channel-reverse = Канал Reverse
gizmo-channel-off = Канал Off
gizmo-cargo-remove = Извлечь { $item }
gizmo-slot-control = Встраиваемый контроллер
gizmo-block-throw = Бросить
gizmo-block-replay = Воспроизвести
gizmo-case-unpowered = Для работы закрепите корпус и подведите питание.
gizmo-case-arm-incompatible = Контроллер руки работает в корпусе манипулятора, робота или дрона.
gizmo-over-budget = Плата перегружена. Пропущено { $count } событий или операций.
gizmo-charge-armed = Заряд взведён!
gizmo-light-shared = Все светодиоды управляют одним источником света.
gizmo-disasm-title = GZ-4 · Дизассемблер
gizmo-disasm-stage = Трассировка { $stage } / { $total }
gizmo-disasm-input = x - память    0-9, A-F - R0    Enter - ввод    q - выход
gizmo-disasm-retry = Ошибка. Трассировка начата заново.


gizmo-part-weaponmount = оружейное крепление
gizmo-role-weaponmount = оружейное крепление
gizmo-part-trigger = контроллер спуска
gizmo-role-trigger = контроллер спуска
gizmo-part-ammo = контроллер боезапаса
gizmo-role-ammo = контроллер боезапаса
gizmo-part-servo = поворотная платформа
gizmo-role-servo = поворотная платформа
gizmo-part-iff = опознаватель «свой-чужой»
gizmo-role-iff = опознаватель «свой-чужой»
gizmo-part-safety = программируемый предохранитель
gizmo-role-safety = программируемый предохранитель
gizmo-part-fancharge = направленный заряд
gizmo-role-fancharge = направленный заряд

gizmo-solder-station = ПАЙКА  /  КОНТАКТЫ
gizmo-solder-guide = 1  Зажмите ЛКМ на ножке
    2  В зелёной зоне нажмите ПКМ
    3  Во второй отпустите ЛКМ

gizmo-solder-flip = Перевернуть плату
gizmo-solder-to-back = Лицевая  →  Перевернуть
gizmo-solder-to-front = Оборот  →  Перевернуть
gizmo-solder-faces = Лицевая  { $front } / { $top }
    Оборот  { $back } / { $bottom }
gizmo-palette-empty = Нет свободных деталей
gizmo-block-key = Поле
gizmo-block-action = Действие
gizmo-action-grab = Поднять
gizmo-action-take = Извлечь
gizmo-action-drop = Положить
gizmo-action-insert = Вставить
gizmo-action-use = Применить
gizmo-action-north = На север
gizmo-action-east = На восток
gizmo-action-south = На юг
gizmo-action-west = На запад
gizmo-action-forward = Вперёд
gizmo-action-reverse = Назад
gizmo-action-stop = Остановить
gizmo-action-clear = Очистить
gizmo-action-arm = Взвести
gizmo-action-disarm = Снять взвод
gizmo-action-trigger = Активировать
gizmo-layout-error-invalidname = Имя детали должно состоять из её префикса и положительного номера без начальных нулей.
gizmo-control-read-only = Только чтение. Для управления проверьте доступ по ID-карте и блокировку устройства.
gizmo-terminal-restore = Для восстановления защиты введите safety reset.

gizmo-mount-occupied = Здесь уже что-то висит.
gizmo-case-rename = Переименовать корпус
gizmo-case-rename-prompt = Введите название до 40 знаков. Оставьте поле пустым, чтобы вернуть исходное имя.
gizmo-case-invalid-name = Выберите название до 40 знаков без квадратных скобок и служебных символов.

gizmo-template-title = Шаблоны плат гизмосов
gizmo-template-hint = Для сохранения возьмите запаянную плату в активную руку.
gizmo-template-name = Название шаблона
gizmo-template-save = Сохранить
gizmo-template-print = Напечатать
gizmo-template-count = Деталей { $count }
gizmo-template-empty = Сохранённых шаблонов пока нет.
gizmo-template-denied = Терминал доступен только администраторам.
gizmo-template-name-error = Введите новое название до 40 знаков без квадратных скобок.
gizmo-template-board-error = Возьмите в активную руку плату с законченной пайкой.
gizmo-template-full = В каталоге шаблонов уже { $limit } записей. Новые шаблоны сохранить нельзя. Печать доступна.
gizmo-template-too-large = Этот шаблон слишком большой. Сократите программу или упростите схему.
gizmo-template-io-error = Не удалось открыть хранилище шаблонов. Проверьте журнал сервера.
gizmo-template-saved = Шаблон «{ $name }» сохранён.
gizmo-template-printed = Плата «{ $name }» напечатана.

gizmo-case-service-closed = Чтобы достать плату или переименовать корпус, приложите ID-карту с доступом НИО. Можно использовать КПК с такой картой.
gizmo-case-service-open = Вы открыли корпус. Чтобы закрыть его, снова приложите ID-карту.
gizmo-case-service-denied = На карте нет доступа НИО.
gizmo-case-service-unlocked = Вы открыли корпус. Теперь можно достать плату или переименовать прибор.
gizmo-case-service-locked = Вы закрыли корпус.

ent-GizmoAdminTerminal = админский терминал гизмосов
    .desc = Сохраняет шаблоны запаянных плат и печатает их копии. Доступен только администраторам.

gizmo-part-pointer = Датчик указаний
gizmo-role-pointer = датчик указаний
gizmo-part-stationradio = Модуль станционной связи
gizmo-role-stationradio = модуль станционной связи
gizmo-event-point = оператор указал на объект
gizmo-target-pointed = указанный объект
gizmo-slot-combat = Плата боевых модификаций
ent-GizmoPartPointer = датчик указаний
    .desc = Считывает жест оператора по СКМ. Используйте on point pointer1 и target pointed.
ent-GizmoPartStationRadio = модуль станционной связи
    .desc = Вставьте ключ шифрования в корпус. Список доступных каналов даст read(com1, "channels").
ent-GizmoCombatUpgrade = плата боевых модификаций
    .desc = Вставьте её в 3D-принтер гизмосов, чтобы печатать боевые детали.

gizmo-part-speechsynthesizer = Синтезатор речи
gizmo-role-speechsynthesizer = синтезатор речи
gizmo-voice-preset = Голос
gizmo-voice-female = Женский (ЦИИ)
gizmo-voice-male = Мужской (охранный борг)
gizmo-voice-robot = Обычный борг
gizmo-drive-patrol = патруль по маякам
ent-GizmoPartSpeechSynthesizer = синтезатор речи
    .desc = Ставится вместо динамика. В роботе озвучивает текст голосом ЦИИ, охранного или обычного борга. Выберите голос командой write tts1 "voice" "male".
gizmo-robot-halt = Аварийно остановить робота
gizmo-robot-resume = Возобновить работу робота
gizmo-robot-load-id = Вставить ID-карту управления
gizmo-robot-eject-id = Извлечь ID-карту управления
gizmo-robot-transfer = Передать управление ({ $name })
gizmo-robot-control = Теперь вы управляете роботом.
gizmo-robot-camera = Камера робота
gizmo-robot-report =
    Режим { $mode } · заряд { $charge } · точка { $point }
    Оператор { $owner } · цель { $target }
    Модули { $parts }
    Последняя ошибка { $error }
gizmo-control-buttons = Откройте меню пульта и выберите кнопку.
gizmo-part-charger = модуль зарядки
gizmo-role-charger = зарядка
ent-GizmoPartCharger = модуль зарядки робота
    .desc = Робот с этим модулем расходует заряд на движение. Для подзарядки поставьте его на станцию боргов.
ent-GizmoCaseController = многокнопочный пульт гизмоса
    .desc = Поставьте несколько кнопок на плату и нажимайте их по отдельности через меню пульта.
gizmo-robot-stopped = Включена аварийная остановка.
gizmo-robot-flat = Батарея разряжена. Поставьте робота на станцию зарядки боргов.

gizmo-bench-begin = К пайке
gizmo-bench-edit = Вернуться к разводке
gizmo-bench-repair = Перепаять контакты
gizmo-bench-remove = Выпаять деталь
gizmo-bench-strip = Выпаять всё
gizmo-bench-fixed = Сначала выпаяйте деталь { $part }. Установленные детали отмечены бирюзовой полосой.
gizmo-bench-strip-first = Перед очисткой платы выпаяйте оставшиеся детали.
gizmo-bench-recycle = Разобрать деталь
gizmo-recycled = Вы разобрали деталь «{ $part }». Стол выдаст материалы, когда накопится целый лист.
gizmo-schematic-name = Название схемы
gizmo-schematic-library = Мои схемы
gizmo-schematic-save = Запомнить схему
gizmo-schematic-load = Загрузить
gizmo-schematic-limit = Укажите название до 40 символов. Если все 16 мест заняты, сохраните под старым именем.
gizmo-schematic-saved = Схема «{ $name }» сохранена.
gizmo-schematic-empty = Выберите сохранённую схему или разместите детали на плате.

gizmo-block-function = Функция
gizmo-block-call = Вызвать
gizmo-block-return = Вернуть
gizmo-block-hand = Рука
gizmo-block-slot = Номер слота для take
gizmo-block-hint-args = Аргументы через запятую
gizmo-script-unknown-call = Функция { $name } не объявлена.
gizmo-script-arity = Проверьте вызов { $name }. Нужное число аргументов равно { $count }.
gizmo-script-call-depth = Слишком много вложенных вызовов. Проверьте, где функция вызывает себя.

gizmo-target-item = ближайший предмет
gizmo-target-door = ближайшая дверь
gizmo-target-machine = ближайшая машина
gizmo-target-object = ближайший объект
gizmo-target-nextobject = следующий объект

gizmo-scope-title = Осциллограф гизмоса
gizmo-scope-code = Последняя выполненная строка
gizmo-scope-vars = Переменные
gizmo-scope-trace = История выполнения
gizmo-scope-pins = Питание и сигналы
gizmo-scope-pause = Пауза
gizmo-scope-resume = Продолжить
gizmo-scope-step = Следующее событие
gizmo-scope-empty = На плате нет работающей программы.
gizmo-scope-locked = Проверьте доступ к корпусу и отключите второй осциллограф.

gizmo-script-flow = Проверьте имя, аргументы и допустимость операции.
gizmo-script-wait = Действие не завершилось за 30 секунд.
gizmo-script-limit = Превышен лимит коллекции или очереди.

gizmo-config = Настройка мультитулом. Введите имя = значение
gizmo-config-ok = Настройки сохранены на плате.

gizmo-hat-remove = Снять головной убор

gizmo-unclip = Отсоединить гизмос

gizmo-part-compactcpu = компактный микроконтроллер
gizmo-part-industrialcpu = промышленный микроконтроллер
gizmo-part-ecocpu = экономичный микроконтроллер
gizmo-part-channelcpu = многоканальный микроконтроллер
gizmo-part-mathcpu = вычислительный сопроцессор
gizmo-part-graphicscpu = графический сопроцессор
gizmo-part-lidar = лидар
gizmo-part-mapper = картограф
gizmo-part-scales = электронные весы
gizmo-part-proximity = датчик сближения
gizmo-part-randomizer = генератор случайных чисел
gizmo-part-watchdog = сторожевой таймер
gizmo-part-energylink = передатчик энергии
gizmo-part-backupcell = резервная батарея
gizmo-part-networkscanner = сетевой сканер
gizmo-part-photo = модуль наблюдения
gizmo-part-clip = модуль крепления
gizmo-part-priority = блок приоритетов
gizmo-part-tooldrive = инструментальный привод
gizmo-part-pdalink = адаптер КПК
gizmo-part-tagwriter = программатор меток
gizmo-role-automation = модуль автоматики

gizmo-parts-filter = Название или префикс детали
gizmo-tool-lock = Закрепить детали
gizmo-tool-redo = Вернуть
gizmo-server-a = Модуль A
gizmo-server-b = Модуль B

gizmo-version-not-found = На плате нет такой доступной версии.

gizmo-bench-export = На диск
gizmo-bench-import = С диска
gizmo-bench-disk-hand = Возьмите диск данных в активную руку.
gizmo-bench-exported = Схема записана на диск.

gizmo-import-error = Проверьте библиотеку { $name }, её зависимости и общий размер программы.
gizmo-import-ok = Программа с библиотеками прошла проверку.

gizmo-accept-item = Взять предложенный предмет
gizmo-offer-item = Робот предлагает { $item }. Возьмите предмет через контекстное меню робота за 10 секунд.

gizmo-part-animator = привод мимики

gizmo-part-magboot = магнитные опоры

gizmo-part-guard = щит робота

gizmo-part-impactlog = регистратор удара

gizmo-part-distress = аварийный маячок

gizmo-part-companion = ядро характера

gizmo-part-bumper = контактный бампер

gizmo-part-pigment = колориметр

gizmo-part-synth = тональный генератор

gizmo-part-raceclock = судейский модуль

gizmo-part-holostage = сценический проектор

gizmo-part-subboard = разъём дочерней платы

gizmo-access-kit = Настроить гизмос мультитулом
gizmo-access-help = deny=arm,move или allow=arm. Ещё есть radio, station, people, audio и weapons. Для границы введите zone=mark на двух углах, затем zone=on. Запрещено
gizmo-access-pet = Погладить
gizmo-access-hug = Обнять

gizmo-net-map = Схема / проверки
gizmo-net-line = Цепь { $id }
gizmo-contact-label = Подпись и Enter

gizmo-attach-board = Подключить дочерний гизмос
gizmo-detach-board = Отсоединить дочерний гизмос

gizmo-match-watch = Зритель. Рекорд картриджа { $best }
gizmo-match-player = Игрок { $seat }. Рекорд картриджа { $best }

gizmo-part-powerfeed = Энергетический интерфейс
gizmo-role-powerfeed = энергетический интерфейс
gizmo-part-airfeed = Интерфейс воздушной сигнализации
gizmo-role-airfeed = интерфейс воздушной сигнализации
gizmo-part-securityfeed = Охранный интерфейс
gizmo-role-securityfeed = охранный интерфейс
gizmo-part-sciencefeed = Исследовательский интерфейс
gizmo-role-sciencefeed = исследовательский интерфейс
gizmo-part-crewfeed = Интерфейс манифеста
gizmo-role-crewfeed = интерфейс манифеста
gizmo-part-shiftclock = Станционные часы
gizmo-role-shiftclock = станционные часы
gizmo-feed-linked = Подключение установлено. Источник данных: { $source }.
gizmo-feed-denied = Нет доступа к прибору. Проверьте ID-карту и права на настройку платы.

gizmo-schematic-size = Файл схем переполнен. Сохраните схему на диск.

gizmo-guide-status = Подключение
gizmo-guide-pins = Контакты
gizmo-guide-parts = Детали платы. Для подробностей введите help и имя детали.
gizmo-guide-unknown = Деталь не найдена. Проверьте имена на плате.
gizmo-guide-none = На плате нет доступных деталей.
gizmo-guide-alias = В коде используйте имя { $name }.
gizmo-guide-commands = Команды и события
gizmo-guide-fields = Поля для read
gizmo-guide-feed = Для привязки щёлкните корпусом по прибору с нужной ID-картой.
gizmo-guide-example = Пример для этой платы
gizmo-guide-passive = Работает без отдельной команды.
gizmo-guide-throw = Из руки предмет летит к цели или вперёд. Тяговый модуль бросает вперёд.
gizmo-guide-throw-missing = Нужен модуль руки или тяговый модуль.
gizmo-guide-index = :help parts   :help button1   :help save   :help bench   :help siren   :help robots   :help multitool   :help radio   :help throw   :help editor   :help functions   :help events   :help ui   :help game   :help examples   :help errors
gizmo-guide-keys = Вверх, вниз, PgUp, PgDn. Закрыть по Esc или Q.

gizmo-reject-item = Отказаться от предмета

gizmo-race-winner = Победитель { $robot }! Время { $time } с.

gizmo-guide-examples = Пример загружает программу и панель. Сохраните текущий текст. Запись на плату выполняет только :flash.
gizmo-guide-events = Укажите событие после on. Для датчиков delta задаёт порог изменения, cooldown задаёт паузу в секундах.
gizmo-guide-functions = В скобках указаны параметры. Многоточие означает, что аргументы зависят от операции.
gizmo-guide-ui =
    GizmoUI
    Экранчик с питанием и сигналом от процессора открывает интерфейс только в окне. После прошивки используйте корпус в руке или выберите «Открыть управление» через ПКМ. Для вывода на стену нужен настенный дисплей.
    Справочник по тегу или атрибуту. Введите :help ui slider или :help GizmoUI tiles.
    :ui   :preview   :board   :make   :flash
    screen page row column grid table scroll when
    style heading text icon lamp readout progress meter chart log
    button switch input slider select number stepper tabs list dpad keypad
    access verb action inspect component sprite portrait map drag
    dialog palette slot ledger notice effect tip
    id value options name min max step equals unit lines
    theme color background size align gap cols weights height
    mode wall tiles glow marquee mount network limits
    :example dispatch   :example batch   :example pilot
    :example remote   :example video   :example pda
    Монтаж. Возьмите дисплей в руку и нажмите ЛКМ по стене. Снимайте гаечным ключом.
    Том 9 содержит справочник и готовые панели. Команда :example air загружает программу и разметку.
gizmo-guide-game = Откройте :game, напишите обработчики, проверьте программу и запустите её через :run. Запишите игру на картридж командой :flashcart.
gizmo-guide-errors = Проверьте цель, расстояние, свободную руку и выбранный отсек.
gizmo-guide-access = Проверьте карту, доступ к оборудованию и питание. Если истекло время ожидания, проверьте условие события.

gizmo-example-locked = Сначала откройте замок платы.
gizmo-example-busy = Сохраните оба буфера. Команда :example! имя заменит код и разметку.

gizmo-editor-rewrite = Изменение отклонено. Проверьте имя, совпадения и размер программы.

gizmo-preview-scheme = Просмотр и сравнение
gizmo-preview-cost = Стоимость деталей
gizmo-preview-resources = Контакты { $pins }, медь { $copper }
gizmo-preview-missing = Без цены { $n } шт.
gizmo-preview-diff = Изменения к текущей плате
gizmo-preview-traces = Дорожки +{ $add } / -{ $del }
gizmo-preview-vias = Переходы +{ $add } / -{ $del }

gizmo-pda-prompt = Команда для гизмоса. До 96 символов.

gizmo-dock-check = Диагностика робота
gizmo-dock-unload = Выгрузить груз
gizmo-dock-flash = Скопировать программу с платы в руке
gizmo-dock-swap = Заменить плату робота

gizmo-part-siren = модуль проблесковых маяков

gizmo-guide-save =
    Откройте GizmoHUB кнопкой на терминале или командой :hub. В оболочке введите hub.
    Войдите в аккаунт SS14. Сервер может потребовать привязку Discord и стаж работы в НИО. Писать код, собирать платы и играть можно без HUB.
    Выберите «Мои», создайте закрытый репозиторий и укажите имя работы. Нажмите кнопку сохранения под просмотром.
    :w lamp откроет окно с именем lamp. Подтвердите сохранение в выбранном репозитории.
    В :board сохранится код. В :ui сохранится разметка. В :game сохранится игра.
    «С платы» берёт прошивку, блоки, схему и панель со вставленной платы. Изменения в редакторе сначала прошейте через :flash.
    «Обзор» показывает опубликованные работы. В «Топе» они отсортированы по лайкам. Копия попадает в «Мои».
    Для загрузки выберите файл и версию. Проверьте содержимое справа. Подтвердите замену черновика повторным нажатием.
    У каждого файла есть история версий. При публикации репозитория она станет видна всем участникам HUB.
    Игры и карты открываются в «Пикселе». Схемы открываются на монтажном столе. Для библиотек введите :help nuggets.
    В «Народных» собраны работы игроков, которые выбрали админы. Откройте «Обучение» или введите :learn для примеров.
    В «Станциях» выберите карту, отдел и номер точки GPS. Скопируйте команду в обработчик события.

gizmo-guide-nuggets =
    Напишите в редакторе отдельную функцию без обработчиков событий.
    function bonus(n)
      return n * 2
    end
    Откройте :hub, создайте проект и выберите «Добавить файл». Введите points и нажмите «В Nuggets».
    Для общего доступа откройте «Управление» и опубликуйте проект. Проверьте все версии файлов.
    В другом проекте откройте :nuggets, выберите автора и версию. Нажмите pull. Редактор останется как был.
    В начале программы напишите include points. В обработчике можно вызвать score = bonus(5).
    Для точной версии укажите include points v3. При сборке копия функций занимает часть лимита кода.
    На другом терминале откройте HUB или введите libs в sh. Для удаления своей копии введите drop points.

gizmo-guide-git =
    Вводите команды в sh. Названия с пробелами берите в кавычки.
    init rover   Создать закрытый проект. Для существующего проекта введите use rover.
    add main   Запомнить текущий текст как main. Перед push повторите add после правок.
    add ui panel   Добавить открытую разметку. Для функций есть add lib points, для игры add game race.
    status   Показать список. reset очищает список, редактор остаётся как был.
    push   Сохранить все добавленные файлы вместе. Для публичного проекта используйте push!
    pull code main   Загрузить код из выбранного проекта. Для замены черновика есть pull! code main.
    pull Astra/Математика points v3   Взять библиотеку. В коде напишите include points.
    libs   Обновить список библиотек. Подробности в :help nuggets.
    В карточке проекта можно изменить описание. В Issues игроки пишут замечания, автор меняет статус.

gizmo-guide-bench =
    Выпаяйте деталь, чтобы освободить её место и вернуться к разводке. Бирюзовая полоска отмечает припаянные детали.
    Для повторного использования схемы откройте GizmoHUB на монтажном столе, выберите репозиторий и нажмите «Сохранить схему».
    Чтобы собрать копию, вставьте подходящую заготовку. В HUB выберите схему или плату, затем нужную версию.
    Проверьте дорожки и расположение деталей. После загрузки подтвердите разводку на столе и приступайте к пайке.
    Без заготовки доступен просмотр. Материалы, припой и детали для каждой копии понадобятся свои.

gizmo-guide-siren =
    Модуль проблесковых маяков   +  -  s
    Работает на восьми шасси, рамке, программируемой тележке и сигнализации. На других устройствах свет и звук не включатся.
    siren("medical","security",6)   медицинские огни и сирена шлема СБ на 6 секунд
    Свет   medical, security, amber. Звук   medical, security, silent.
    siren("amber","silent",5)   только свет
    Мультитулом введите отдельно sirenlight=security и sirensound=medical. Вызов siren(1) включит эту пару на 6 секунд.
    siren("off") выключает модуль сразу. Длительность от 1 до 10 секунд, пауза после остановки 3 секунды.
    Поля light и sound показывают текущие режимы. При volume=0, deny=audio или занятом звуковом канале могут остаться только огни.
    Код для кнопки и панели   :help beacon-demo
    Сбоку виден ближний маяк. При развороте цвета меняются местами. У рамки, тележки и сигнализации один ракурс.

gizmo-guide-robots =
    Шасси и перевозка
    На санитаре write motor1 "seat" "bed" раскладывает даже пустое кресло. Режим "chair" поднимает спинку, а "auto" возвращает автоматику.
    При критическом состоянии и после смерти пассажир всегда лежит. read(motor1, "seat") даёт режим. Поля occupied и reclined показывают, занято ли кресло и разложено ли оно.
    Для движения нужен сервопривод. Дроны летают сами. Доступ через шлюз даёт вставленная карта. Рука держит один предмет.
    На санитаре выберите пациента в крите или после смерти. Для strap() и unstrap() нужна рука.
    Когда кресло занято, шапка скрыта. В крите и после смерти кресло раскладывается по центру. После стабилизации спинка поднимается.
    См. также help arm1, help dock, help eyes и help siren.

gizmo-guide-multitool =
    Вводите по одной настройке в меню мультитула
    volume=35 задаёт предел громкости. Ноль отключает звук.
    deny=arm,weapons запрещает руку и оружие. allow=arm возвращает доступ к руке.
    Другие ограничения   move, station, people, audio, radio.
    sirenlight=amber и sirensound=silent задают режимы для siren(1).
    zone=mark отмечает один угол. Повторите на противоположном углу и введите zone=on. Для отмены есть zone=off.
    Для обновления платы см. help network.

gizmo-guide-radio =
    У станционного приёмника выберите channel из channels. Режим listen принимает on или off, signal показывает приём за 15 секунд. Для тихого сигнала уведомления задайте volume от 1 до 100 и установите звуковой банк.
    Связь и подтверждение доставки
    На приёмнике задайте write wifi1 "address" "dock". На отправителе укажите write wifi1 "to" "dock", затем send wifi1 "check".
    При рассылке всем получатели обслуживаются по кругу. Под нагрузкой часть сообщений пропускается.
    Поля delivered и skipped описывают последнюю отправку. Для важного действия дождитесь ответа приёмника и задайте тайм-аут.
    Для network("flash","dock") нужны сервер, общий оператор, общий канал и совместимая плата. На приёмнике разрешите адрес отправителя через firmware=имя на 30 секунд. Отмена через firmware=off.

gizmo-guide-editing =
    Файлы   :hub   :nuggets   :help git   :version 1   :errors
    Режимы   :board   :ui   :game   :preview   :make   :flash   :flashcart
    Примеры   :example   :example air   :example! air заменяет черновик
    Подсказки   :help save   :help bench   :help multitool   :help siren

gizmo-guide-alarm =
    alarm(1) включает встроенный сигнал настенной сигнализации. alarm(0) выключает его. Для выбора огней и звука установите отдельный модуль и откройте help siren.

gizmo-guide-photo =
    picture() сохраняет на плате значки и позиции до 12 видимых объектов. Снимок смотрят на осциллографе. Поле last возвращает подпись. Новый снимок заменяет старый. picture("clear") стирает его.

gizmo-guide-eyes =
    eyes("blink") даёт одно моргание. eyes("off") возвращает штатный визор. Для жеста попробуйте emote("wave"), для номера на корпусе paint("number",42).

gizmo-guide-dock =
    dock(1,"unload") отправляет на зарядку при низком заряде. dock("now","unload") отправляет сразу. Инструменты останутся в кассете. После зарядки робот вернётся к доступной цели.

gizmo-guide-arm =
    Выберите нож и выполните grab arm1. Затем выберите хлеб и выполните apply arm1. Подставьте имя своей руки. Для броска выберите цель и используйте throw arm1.

gizmo-guide-watchdog =
    Подавайте сигнал сторожевому таймеру чаще чем раз в 15 секунд. listen("backup") разрешает откат к сохранённой безопасной версии.

gizmo-guide-note =
    Для партии используйте music(notes, repeat, volume, instrument). До 128 чисел от -12 до 12 в массиве. Темп задаёт rhythm(bpm). Остановить партию можно через music("stop").
    Звуки   ding, beep, boop, chime, click. Длительность от 0,05 до 2 секунд. Громкость ограничена настройкой volume.

gizmo-guide-gps =
    Маршрут GPS по координатам
    write gps1 "grid:1" vector(12.5, 5.5) запишет точку 1 на сетке станции. Она движется вместе со станцией.
    write gps1 "map:2" vector(40, -7) задаст точку 2 в координатах карты. Она останется на месте.
    Укажите номер от 1 до 16. Координаты от -8192 до 8192. После записи проверьте read(gps1, "result").
    read(gps1, "exists:1") проверяет наличие точки. Поля grid:1 и map:1 возвращают вектор. Для отдельных чисел есть gridx:1, gridy:1, x:1 и y:1.
    Для разового рейса выполните write gps1 "select" 1 и drive motor1 beacon.
    drive motor1 patrol обходит точки по номерам и пропускает недоступные. Менять точки можно в пути. write gps1 "clear" 2 удалит вторую.
gizmo-guide-seat =
    На санитаре write motor1 "seat" "bed" раскладывает даже пустое кресло. Режим "chair" поднимает спинку, а "auto" возвращает автоматику.
    При критическом состоянии и после смерти пассажир всегда лежит. read(motor1, "seat") даёт режим. Поля occupied и reclined показывают, занято ли кресло и разложено ли оно.
gizmo-guide-motion =
    Цель задаётся объектом, вектором координат или направлением и числом клеток. Пример шага вперёд   move("forward",1).
    move(vector(x, y)) действует в пределах 15 клеток. Для дальних поездок используйте GPS. См. :help gps.

gizmo-guide-machine =
    Производство   state, output, stock, batch, pause, resume, composition, reclaimstate, reclaim.
    Газ   pipe, supply, canister, tank, fill. Нужна карта атмосферного техника. Точный пример доступен через :example fill.
    machine("state","SheetSteel") проверяет рецепт, выход и запас сырья. missing:Coal означает нехватку угля.
    Для станка запросите recipes, materials, queue или jobs. Для почты используйте destinations, address, recipient, mail и forward. Для мусоропровода есть pressure, count, ready. Подписка на прибытие через machine("watch").

gizmo-guide-station =
    Подписка   station("watch"), отмена   station("unwatch"). Для шлюза выберите первую дверь и вызовите station("cycle","in",otherDoor,vent). Проверяйте cycleState, для остановки есть cancelCycle.

gizmo-save-storage-failed = Изменения остались в памяти. Сервер не смог записать файлы. Повторите сохранение.

gizmo-guide-ui-unknown = Тема GizmoUI не найдена. Выберите имя из списка.

gizmo-guide-ui-screen =
    screen   Экран
    Один корень на файл. Дочерние элементы идут сверху вниз. Группы задают раскладку, а параметры screen управляют темой, совместной работой и видом снаружи.
    <screen theme="medical" gap="6">
      <text>OK</text>
    </screen>
    :help ui theme   :help ui mode   :help ui wall   :help ui tiles

gizmo-guide-ui-page =
    page   Страница
    Ставьте прямо в screen. Первой открывается первая объявленная страница. Элементы вне страниц видны всегда. Из on click вызовите ok = page("main"). Успешный переход вернёт 1.
    <page id="main"><text>OK</text></page>
    :help ui mode   :help ui id

gizmo-guide-ui-row =
    row   Строка
    Ставит соседей слева направо. Для двух карточек добавьте две column. Задайте gap самой строке, чтобы изменить расстояние между ними.
    <row gap="6"><text>A</text><text>B</text></row>
    :help ui column   :help ui gap

gizmo-guide-ui-column =
    column   Колонка
    Ставит элементы сверху вниз. Внутри row образует отдельную колонку. Фон объединяет подпись и число, цвет подписей задайте отдельно.
    <column background="blue">
      <text>O2</text>
      <text value="{ "{" }oxygen{ "}" }"/>
    </column>
    :help ui row   :help ui background

gizmo-guide-ui-table =
    table   Таблица
    Соберите одинаковые row с числом ячеек от 1 до 8 без фона и weights. Столбцы выровняются по ширине. При разном числе ячеек или оформленных строках останутся отдельные ряды.
    <table><row><text>A</text><text>B</text></row></table>
    :help ui row   :help ui gap

gizmo-guide-ui-scroll =
    scroll   Длинный список
    Ограничивает высоту длинной группы и прокручивает её отдельно от окна. Кнопки, которые нужны постоянно, поставьте за пределами scroll.
    <scroll height="96"><text>A</text><text>B</text></scroll>
    :help ui height   :help ui gap

gizmo-guide-ui-style =
    style   Именованный стиль
    Объявите до обращения и закройте через />. В style можно задать size, color, align, gap и background. Ссылка style="big" берёт один стиль. Свой атрибут элемента важнее при любом порядке записи. Дети стиль не наследуют.
    <style id="big" size="24" color="gold"/>
    <text style="big">O2</text>
    :help ui size   :help ui color   :help ui background

gizmo-guide-ui-heading =
    heading   Заголовок
    Показывает подпись или значение. Размер по умолчанию тот же, что у text. На стене первый заголовок или первая постоянная надпись занимает верхнюю строку.
    <heading size="22" align="center">O2</heading>
    :help ui text   :help ui size   :help ui wall

gizmo-guide-ui-text =
    text   Надпись
    Пишите постоянную подпись между тегами. Для показания используйте value. Если нужны единицы, соберите строку вместе с числом в программе или поставьте рядом вторую надпись.
    <text color="gold" value="{ "{" }count{ "}" }"/>
    :help ui value   :help ui align

gizmo-guide-ui-icon =
    icon   Значок
    Укажите name. Можно менять цвет и выравнивание. На стене используется первый значок. Размер символа задан шрифтом клиента.
    <icon name="heart" color="red"/>
    :help ui name   :help ui color

gizmo-guide-ui-progress =
    progress   Полоса заполнения
    Показывает долю от 0 до max. При used = 6 заполнится 60%. Значения за пределами шкалы прижимаются к краям. Текст вместо числа даёт пустую полосу в окне.
    <progress value="{ "{" }used{ "}" }" max="10" color="gold"/>
    :help ui max   :help ui meter

gizmo-guide-ui-meter =
    meter   Индикатор
    Работает так же, как progress. Передавайте число без знака процента. Точное значение удобно вывести рядом через text с той же привязкой.
    <meter value="{ "{" }charge{ "}" }" max="100" color="green"/>
    :help ui progress   :help ui value

gizmo-guide-ui-chart =
    chart   История
    В окне рисует полосу и последние 48 отсчётов. Отсчёт добавляется при обновлении окна. При пересборке страницы история начинается заново. Это не журнал измерений платы.
    <chart value="{ "{" }level{ "}" }" max="100" color="blue"/>
    :help ui max   :help ui progress

gizmo-guide-ui-button =
    button   Кнопка
    Нажатие вызывает on click "go". В input() придёт строка "1". Подпись можно брать из value. На действия влияет id, поэтому надпись можно менять.
    <button id="go" color="green">OK</button>
    :help ui id   :help ui value

gizmo-guide-ui-switch =
    switch   Переключатель
    В on click "lamp" сохраните lit = input(). Строка "1" означает включение, "0" выключение. Привязка value возвращает состояние на кнопку. Подпись остаётся прежней.
    <switch id="lamp" value="{ "{" }lit{ "}" }">LED</switch>
    :help ui value   :help ui button

gizmo-guide-ui-input =
    input   Поле ввода
    Введите до 80 символов и нажмите Enter. В on click "note" сохраните message = input(). Имя поля служит подсказкой. Для вывода сохранённого текста добавьте text.
    <input id="note"/>
    :help ui id   :help ui text

gizmo-guide-ui-slider =
    slider   Ползунок
    При движении передаёт округлённое целое от 0 до max в виде строки. В on click "setpoint" пишите level = num(input()). Покажите принятый уровень рядом. Ползунок не считывает value.
    <slider id="setpoint" max="10"/>
    :help ui max   :help ui input

gizmo-guide-ui-select =
    select   Список
    При выборе в on click "where" приходит текст пункта. Сохраните dest = input(). Для начального значения задайте переменную в on start. Само открытие списка не отправляет выбор.
    <select id="where" options="Bar|Med|Cargo"/>
    :help ui options   :help ui input

gizmo-guide-ui-id =
    id   Имя элемента
    У стиля, страницы и каждого элемента управления должно быть имя. Сначала строчная латинская буква. Далее такие же буквы, цифры и _. Всего до 24 символов. Имена кнопок и полей уникальны во всём окне, даже на разных страницах.
    <button id="bay_2">OK</button>
    :help ui button   :help ui page

gizmo-guide-ui-value =
    value   Привязка
    В скобках одно имя. Окно читает переменную count. Поле, записанное через ok = screen("count", 6), имеет приоритет. Доступно у text, heading, button, switch, progress, meter, chart, when, stepper, tabs, list, lamp, readout и log. Выражения вычисляйте в программе.
    <text value="{ "{" }count{ "}" }"/>
    :help ui text   :help ui switch

gizmo-guide-ui-max =
    max   Верхняя граница
    Целое от 1 до 1000000, обычно 100. У slider, number и stepper ограничивает ввод. У progress, meter и chart меняет масштаб, сама переменная сохраняет своё значение.
    <meter value="{ "{" }used{ "}" }" max="10"/>
    :help ui slider   :help ui chart

gizmo-guide-ui-options =
    options   Пункты списка
    До 10 вариантов через знак |. Вся строка с разделителями занимает до 96 символов. Для передачи держите каждый вариант в пределах 80 символов. Пробелы по краям входят в ответ.
    <select id="side" options="A|B|C"/>
    :help ui select

gizmo-guide-ui-name =
    name   Набор значков
    Только у icon. Выберите ok, alert, power, robot, lock, heart или arrow. Название пишите строчными буквами.
    <icon name="power"/>
    :help ui icon

gizmo-guide-ui-theme =
    theme   Тема окна
    У screen тема station даёт мятный акцент по умолчанию. У medical он голубой, у mono белый, у engineering и industrial золотистый. Для отдельной надписи задайте color.
    Параметр skin меняет оформление окна. Доступны orbit, foundry и phosphor. Цвет табло в мире по-прежнему задаёт theme.
    <screen theme="medical" skin="orbit">
      <sprite source="GizmoRobotWalker" height="128"/>
      <meter value="{ "{" }charge{ "}" }"/>
    </screen>
    Для крупных спрайтов задайте высоту от 64 до 192. Чёрный фон группы получает цвет панели, кнопка с color="green" получает акцент оформления.
    :help ui color   :help ui background

gizmo-guide-ui-color =
    color   Цвет
    У текста, значков и шкал доступны white, green, red, blue, gold. Кнопки и переключатели выделяет только green. Для фона группы используйте background.
    <text color="gold">O2</text>
    :help ui theme   :help ui background

gizmo-guide-ui-size =
    size   Размер шрифта
    Для text и heading выберите целое от 10 до 32. Исходный размер 14. На шрифт кнопок и размер букв на стене не влияет.
    <text size="24">12</text>
    :help ui heading   :help ui align

gizmo-guide-ui-align =
    align   Выравнивание
    Для text, heading и icon. Варианты left, center, right. По умолчанию слева. Меняет положение содержимого в его области, а не порядок колонок.
    <text align="right">42</text>
    :help ui row   :help ui text

gizmo-guide-ui-gap =
    gap   Расстояние
    От 0 до 24, обычно 8. Ставьте на контейнер с соседними элементами. У row задаёт горизонтальный промежуток, у остальных групп вертикальный. Внешних полей не добавляет.
    <row gap="12"><text>A</text><text>B</text></row>
    :help ui row   :help ui column

gizmo-guide-ui-background =
    background   Фон
    У row и column окрашивает группу. Можно сохранить в стиле. У screen выбирает фон на стене. Доступны black, blue, green, gold и red. Без атрибута группа остаётся без цветной подложки.
    <column background="blue"><text>OK</text></column>
    :help ui style   :help ui wall

gizmo-guide-ui-mode =
    mode   Совместная работа
    У screen режим shared общий по умолчанию. В personal у каждого своя страница, данные общие. В exclusive окно занимает один человек. В observe управляет первый, остальные смотрят. Обычно до 8 зрителей.
    <screen mode="personal"><text>OK</text></screen>
    :help ui page   :help ui wall

gizmo-guide-led =
    Диод в нижней рамке настенного дисплея. На составном табло один диод. Управляйте им с основной платы.
    ok = led("green")   Включить зелёный. Доступны red, green, blue, amber, yellow, white и цвет в формате #RRGGBB.
    ok = led(1)   Белый свет. led(0) гасит диод. led("auto") возвращает цвет темы.
    При wall="off" диод работает отдельно, содержимое окна остаётся скрытым.
    Функция возвращает 1 при успехе и 0 для неверного цвета или неподходящего корпуса.

gizmo-guide-ui-wall =
    wall   Вывод на стену
    У screen по умолчанию on. Для вывода нужен shared. При off остаётся окно. На стену попадают заголовок, основное показание, деталь, значок и шкала. Кнопки доступны в окне.
    <screen mode="shared" wall="on">
      <heading>O2</heading>
      <text value="{ "{" }oxygen{ "}" }"/>
    </screen>
    :help ui tiles   :help ui glow   :help ui marquee   :help led

gizmo-guide-ui-tiles =
    tiles   Размер табло
    У screen исходный размер 1x1. Ещё есть 2x1, 1x2, 2x2, 3x2 и 4x2. Вешайте дисплеи вплотную. Если север сверху, плата ставится в левую верхнюю секцию. Остальные оставьте пустыми. При повороте камеры текст остаётся прямым, а табло меняет форму. При неполном наборе изображение сожмётся до одной секции.
    <screen tiles="2x1"><text>OK</text></screen>
    :help ui wall   :help ui mount

gizmo-guide-ui-glow =
    glow   Подсветка
    У screen включает подсветку изображения на стене. По умолчанию on. Выберите off, чтобы её убрать. Питание платы остаётся необходимым.
    <screen glow="off"><text>OK</text></screen>
    :help ui wall

gizmo-guide-ui-marquee =
    marquee   Бегущая строка
    У screen по умолчанию off. Включите on для прокрутки длинной строки на стене. В самом окне текст останется неподвижным.
    <screen marquee="on"><text>OK</text></screen>
    :help ui wall   :help ui tiles

gizmo-guide-ui-grid =
    grid   Сетка
    Раскладывает элементы по колонкам слева направо. Когда ряд заполнен, следующий элемент начинает новый ряд. В каждую ячейку можно вложить группу.
    <grid cols="2"><text>A</text><text>B</text></grid>
    :help ui cols   :help ui gap

gizmo-guide-ui-when =
    when   Условие
    Группа видна, пока значение совпадает с equals. Сервер проверяет все внешние условия при нажатии. Условие скрывает элементы, но не защищает данные от чтения.
    <when value="{ "{" }alarm{ "}" }" equals="fire">
      <text color="red">SOS</text>
    </when>
    :help ui equals   :help ui value

gizmo-guide-ui-number =
    number   Ввод числа
    Введите целое число в пределах min и max и нажмите Enter. В on click "temp" прочитайте t = num(input()). Дробные числа и выход за пределы не принимаются.
    <number id="temp" min="-20" max="60"/>
    :help ui min   :help ui max

gizmo-guide-ui-stepper =
    stepper   Пошаговая настройка
    Кнопки минуса и плюса меняют число на step. Отсчёт начинается с min. В on click "set" сохраните rate = num(input()), чтобы другие зрители увидели новое значение.
    <stepper id="set" value="{ "{" }rate{ "}" }" max="60" step="5"/>
    :help ui min   :help ui max   :help ui step

gizmo-guide-ui-pilot =
    pilot   Управление с клавиатуры и мыши
    <pilot id="drive" mode="robot" access="owner"/>
    Подключите Wi-Fi на обоих устройствах. Приложите пульт к своему роботу с мотором.
    Кликните по области управления. WASD задаёт движение, мышь поворачивает робота, Esc отпускает управление.
    on click "drive" получает через input() события w:down, w:up, aim:90 и другие.
    Доступны w a s d space e q f 1 2 3 4 mouse1 mouse2. Угол от востока против часовой стрелки.
    mode="keys" передаёт только события программе. По умолчанию выбран этот режим.
    :example remote
gizmo-guide-ui-camera =
    camera   Видео с камеры робота
    <camera/> показывает видео в окне. Настенный дисплей в режиме shared выводит его и в мир.
    Приложите пульт к роботу с камерой, затем к дисплею. Каждому устройству нужен Wi-Fi.
    Радиус Wi-Fi 10 тайлов. При наличии сервера на гриде видео работает до 15 тайлов.
    Для личного просмотра используйте <camera access="owner"/>. Чтобы отключить вывод в мир, задайте wall="off" у screen.
    :example video
gizmo-guide-ui-pda =
    КПК   Свои приложения
    Подключите модуль связи с КПК и сохраните программу с GizmoUI.
    Приложите КПК к своему устройству. Откройте «Гизмосы» на КПК в руке или в слоте ID.
    В списке появятся ваши приложения в радиусе 10 тайлов. Название берётся из title у screen.
    :example pda
gizmo-guide-ui-dpad =
    dpad   Пульт движения
    Каждое нажатие передаёт одно слово из up, left, stop, right, down. В on click "drive" прочитайте input(). Дальнейшее движение или отправку команды роботу задаёт программа.
    <dpad id="drive"/>
    :help ui network

gizmo-guide-ui-keypad =
    keypad   Цифровые клавиши
    В on click "key" приходит одна цифра от 0 до 9, clear при C или enter при OK. Собирать число и ограничивать его длину нужно в программе. Ввод не предназначен для секретов.
    <keypad id="key"/>
    :help ui number   :help ui input

gizmo-guide-ui-tabs =
    tabs   Выбор режима
    От 2 до 6 разных вариантов. В on click "pick" сохраните mode = input(). Текущий пункт недоступен для повтора. Для смены содержимого используйте when или вызовите page().
    <tabs id="pick" options="A|B" value="{ "{" }mode{ "}" }"/>
    :help ui options   :help ui when

gizmo-guide-ui-list =
    list   Список из программы
    Задайте jobs = "A|B|C". Из первых восьми разных непустых пунктов получатся кнопки. Пробелы по краям удаляются. В on click "job" читайте input(). Сервер сверит выбор с текущим списком.
    <list id="job" value="{ "{" }jobs{ "}" }"/>
    :help ui value   :help ui select

gizmo-guide-ui-lamp =
    lamp   Лампа состояния
    При совпадении с equals горит цветная точка. В остальных случаях виден серый кружок. Подпись задайте между тегами. На стене рядом с подписью появится плюс или минус.
    <lamp value="{ "{" }power{ "}" }" color="green">AC</lamp>
    :help ui equals   :help ui color

gizmo-guide-ui-readout =
    readout   Показание с единицей
    Берёт значение и приписывает единицу через пробел. Число можно одновременно передать в шкалу. Округление выполняйте в программе.
    <readout value="{ "{" }pressure{ "}" }" unit="kPa" size="22"/>
    :help ui unit   :help ui value

gizmo-guide-ui-log =
    log   Журнал изменений
    В открытом окне сохраняет последние изменения строки. Пустые значения и повторы подряд пропускает. При смене страницы или закрытии история исчезнет. Быстрые изменения между обновлениями могут потеряться.
    <log value="{ "{" }entry{ "}" }" lines="4"/>
    :help ui lines   :help ui value

gizmo-guide-ui-cols =
    cols   Ширина сетки
    Число колонок grid от 1 до 6. По умолчанию 2. Для строк с общей шириной ячеек можно также собрать table из одинаковых row.
    <grid cols="3"><text>1</text></grid>
    :help ui grid   :help ui table

gizmo-guide-ui-weights =
    weights   Пропорции
    У row задайте по числу на каждого ребёнка через запятую. До 8 чисел от 1 до 12. При 2,1 первый элемент получает вдвое больше места, если хватает ширины.
    <row weights="2,1"><text>A</text><text>B</text></row>
    :help ui row

gizmo-guide-ui-height =
    height   Высота списка
    Высота области scroll от 48 до 480. По умолчанию 160. Остальные части экрана останутся на месте при прокрутке списка.
    <scroll height="120"><text>A</text></scroll>
    :help ui scroll

gizmo-guide-ui-lines =
    lines   Глубина журнала
    Оставляет в log от 2 до 12 записей. По умолчанию 5. При переполнении первой уходит самая старая.
    <log lines="6" value="{ "{" }entry{ "}" }"/>
    :help ui log

gizmo-guide-ui-min =
    min   Нижняя граница
    У number и stepper исходное значение min равно 0. Можно указать целое от -1000000 до 1000000, строго меньше max.
    <number id="n" min="-5" max="5"/>
    :help ui max   :help ui step

gizmo-guide-ui-step =
    step   Шаг
    Шаг stepper от 1 до 1000000 и не больше разницы max и min. По умолчанию 1. В примере допустимы только 1, 4 и 7.
    <stepper id="n" min="1" step="3" max="9"/>
    :help ui stepper

gizmo-guide-ui-equals =
    equals   Сравнение
    У when и lamp точное сравнение с непустой строкой, регистр важен. Без атрибута ожидается строка "1".
    <when value="{ "{" }status{ "}" }" equals="ok"><text>OK</text></when>
    :help ui when   :help ui lamp

gizmo-guide-ui-unit =
    unit   Единица измерения
    Только у readout. До 12 символов. Пробел перед единицей ставится автоматически. Без unit выводится само значение.
    <readout value="{ "{" }level{ "}" }" unit="%"/>
    :help ui readout

gizmo-guide-ui-mount =
    mount   Монтаж
    Возьмите дисплей в руку и нажмите ЛКМ по свободному участку стены. Снимайте гаечным ключом. У составного табло плата стоит слева вверху.
    :help ui wall   :help ui tiles

gizmo-guide-ui-limits =
    limits   Пределы
    Разметка до 24000 символов. Узлы, надписи и управление до 128, 64 и 64. С графическим процессором до 192, 96 и 80. Глубина 8, страниц 16. Подписи и привязанные значения до 96 символов. Ввод до 80. Между нажатиями оставьте 0,15 секунды.
    :help ui id   :help ui value

gizmo-guide-ui-network =
    network   Связь плат
    На обеих платах подключите wifi1. Установите общий channel, разные address и адрес получателя to. Приём через on signal wifi1. Радиус 10 тайлов. Закреплённый работающий сервер охватывает всю сетку. Адрес не подтверждает права.
    :help ui mount

lathe-category-gizmo-boards = Платы
lathe-category-gizmo-cases = Корпуса
lathe-category-gizmo-chassis = Шасси
lathe-category-gizmo-tools = Инструменты
lathe-category-gizmo-processors = Процессоры
lathe-category-gizmo-power = Питание
lathe-category-gizmo-sensors = Датчики
lathe-category-gizmo-scanners = Сканеры
lathe-category-gizmo-navigation = Навигация
lathe-category-gizmo-logic = Логика
lathe-category-gizmo-memory = Память
lathe-category-gizmo-radio = Связь
lathe-category-gizmo-station = Станция
lathe-category-gizmo-controls = Управление
lathe-category-gizmo-media = Свет и звук
lathe-category-gizmo-drives = Механизмы
lathe-category-gizmo-cargo = Грузы
lathe-category-gizmo-weapons = Оружие

gizmo-part-injector = автоинъектор
gizmo-role-injector = автоинъектор
ent-GizmoPartInjector = модуль автоинъектора
    .desc = Подаёт смесь из резервуара платы. Дозу задаёт программа.
ent-GizmoInjectorReservoir = резервуар автоинъектора гизмоса
gizmo-injector-level = В резервуаре автоинъектора { $amount } из { $capacity } ед.
gizmo-injector-access = Для заправки нужен доступ оператора или открытый сервисный отсек. Проверьте блокировку и подключение модуля.
gizmo-injector-source = Возьмите открытую ёмкость с реагентами.
gizmo-injector-drain = Слить порцию из автоинъектора
gizmo-injector-prick = { CAPITALIZE($device) } делает вам укол.
gizmo-guide-injector =
    Автоинъектор   +  -  s
    Подайте питание и соедините s с процессором. Для заправки нажмите открытой мензуркой по корпусу. Размер порции задаёт мензурка.
    Для слива возьмите мензурку и выберите «Слить порцию из автоинъектора» в меню корпуса. Заправлять и сливать может оператор или тот, кто открыл сервисный отсек.
    У всех инъекторов на плате один резервуар на 30 ед. и общая пауза 2 с. При смене корпуса смесь остаётся на плате.
    Для прошивки разблокируйте опасные модули. Можно выбрать человека, животное или предмет, в который можно вводить реагенты. Запрет people на корпусе блокирует уколы существам.
    out injector1 5   один укол выбранной цели вблизи. Доза от 0,1 до 15 ед., до двух знаков после запятой. Неполную дозу модуль не вводит.
    on press button1
      target holder
      out injector1 5
    end
    write injector1 "target" "seat"   только пассажир кресла. При пустом кресле укола не будет.
    Вместо seat укажите holder для того, кто держит гизмос или selected для цели команды target.
    read(injector1,"volume")   остаток. capacity даёт объём бака, reagents показывает до восьми компонентов смеси.
    result равен 1 при успехе, last даёт введённую дозу, status сообщает причину отказа.
    idle   ещё не включали. ok   введено. empty   мало смеси. dose   неверная доза. cooldown   идёт перезарядка.
    no_target   нет цели. range   не дотянуться. denied   запрещено. blocked   укол невозможен.
gizmo-open-controls = Открыть управление
gizmo-ui-maximize = На весь экран
gizmo-ui-restore = Свернуть в окно
gizmo-ui-apply = Применить
gizmo-ui-reset = Вернуть
gizmo-reading-stale = показания устарели
gizmo-dialog-ok = Применить
gizmo-dialog-cancel = Отмена

gizmo-guide-ui-access =
    access   Права доступа
    Значения owner, passenger или ID доступа. Правило наследуют вложенные элементы. Сервер проверяет доступ при каждом нажатии. Для ввода используйте mode="personal".
    <row access="Engineering"><button id="fix">Сервис</button></row>

gizmo-guide-ui-verb =
    verb   Действие через ПКМ
    Вложите в when для проверки условия. Выбор вызывает on click "status". Для иконки доступны button, motor, display, sensor, light, speaker, battery.
    <verb id="status" icon="display">Проверить</verb>

gizmo-guide-ui-action =
    action   Панель действий
    В руке и на сиденье появляются быстрые действия. При потере управления они исчезают. Ввод поступает в on click.
    <action id="brake" icon="motor" access="passenger">Остановиться</action>

gizmo-guide-ui-inspect =
    inspect   Осмотр
    Выводит подсказку или показание с единицами при осмотре. Значение обновляет программа.
    <inspect value="{ "{" }level{ "}" }" unit="%">Заряд</inspect>

gizmo-guide-ui-component =
    component   Повторяемые элементы
    Вставьте шаблон через use. В шаблоне $id заменяется префиксом, $label подписью. Вложенные шаблоны запрещены.
    <component id="key"><button id="$id">$label</button></component>
    <use component="key" prefix="go" label="Поехали"/>

gizmo-guide-ui-sprite =
    sprite   Изображение предмета
    Укажите ID прототипа или имя доступного гнезда. Для передачи предмета используйте slot.
    <sprite source="Wrench"/>

gizmo-guide-ui-portrait =
    portrait   Портрет
    self показывает пользователя, passenger пассажира, target видимую цель.
    <portrait source="self"/>

gizmo-guide-ui-map =
    map   Карта
    Перетащите карту для обзора. Щелчок передаёт локальные координаты клетки x,y через input(). Значение для меток имеет вид 3,2|5,7.
    <map id="where" value="{ "{" }points{ "}" }"/>

gizmo-guide-ui-drag =
    drag   Перетаскивание
    Перенесите элемент drag в drop. В on click "dst" вызовите input() для чтения ID источника.
    <drag id="src">Ключ</drag><drop id="dst" options="src">Приёмник</drop>

gizmo-guide-ui-dialog =
    dialog   Диалог
    Без options запрашивает строку. С options предлагает выбор. Отмена даёт input("cancelled") = 1. Пустая строка отличается от отмены.
    <dialog id="pick" options="А|Б">Выберите сектор</dialog>

gizmo-guide-ui-palette =
    palette   Палитра
    Предпросмотр локальный. При подтверждении input() возвращает цвет в формате #RRGGBB.
    <palette id="tone" value="{ "{" }tint{ "}" }"/>

gizmo-guide-ui-slot =
    slot   Физическое гнездо
    При нажатии предмет переходит между рукой и гнездом. Доступны gizmo_in, gizmo_out, gizmo_aux, gizmo_disk. В сейфе доступны bay1 ... bay8.
    <slot id="inlet" source="gizmo_in">Поставить или забрать</slot>

gizmo-guide-ui-ledger =
    ledger   Выдача инструментов
    В сейфе отображает свои выдачи и возвраты. Установщик платы и заведующий складом видят общий журнал. Пример открывается через :example locker.
    <ledger/>

gizmo-guide-ui-notice =
    notice   Сообщение
    Значение показывается при изменении. Для ответа одному посетителю вызовите screen("msg", text, "personal") внутри on click.
    <notice value="{ "{" }msg{ "}" }"/>

gizmo-guide-ui-effect =
    effect   Анимация
    blink включает мигание, fade плавное появление, smooth сглаживает движение индикатора.
    <progress value="{ "{" }qty{ "}" }" max="100" effect="smooth"/>

gizmo-guide-ui-tip =
    tip   Подсказка и подтверждение
    Задайте tip для пояснения. Атрибут confirm у button или slot требует повторного нажатия.
    <button id="halt" tip="Остановка привода" confirm="Подтвердить">Стоп</button>
