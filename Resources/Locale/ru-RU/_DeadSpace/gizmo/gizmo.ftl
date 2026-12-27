job-name-tech-engineer = Учёный-технолог
job-description-tech-engineer = Собирайте гизмосы: печатайте платы, разводите дорожки, травите, паяйте и программируйте. Чините сломанную технику и лечите её от вирусов.
JobTechEngineer = Учёный-технолог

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
station-event-machine-malfunction-announcement = Внимание: зафиксирован скачок напряжения в сети станции. Часть оборудования вышла из строя. Инженерам и техникам НИО необходимо провести ремонт.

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
gizmo-stage-etched = вытравлена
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
gizmo-tool-hint = { $rotate } — поворот   ПКМ — удалить
gizmo-board-zoom-hint = Колесо — масштаб   СКМ — сдвиг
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

## Травильная ванна

gizmo-etch-title = Травильная ванна
gizmo-etch-start = Опустить в кислоту
gizmo-etch-pull = Достать!
gizmo-etch-eject = Забрать плату
gizmo-etch-no-board = Кислоты: { $acid } ед. (нужно { $need }). Вставьте разведённую плату.
gizmo-etch-status = Плата: { $stage }. Кислоты: { $acid } ед. (нужно { $need }).
gizmo-etch-last = Качество травления: { $quality }%.
gizmo-etch-not-drawn = Сначала разведите дорожки на монтажном столе.
gizmo-etch-no-acid = Нужно хотя бы { $need } ед. серной или фторсерной кислоты.
gizmo-etch-under = Недотрав: между дорожками осталась медь ({ $count } перемычек).
gizmo-etch-over = Перетрав: кислота съела { $count } участков дорожек.
gizmo-etch-perfect = Идеальное травление!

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
gizmo-terminal-short = Плюс и минус сошлись. Так бывает, если плату достали из кислоты слишком рано.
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
gizmo-board-stage-drawn = На плате нарисованы дорожки. Её пора травить.
gizmo-board-stage-etched = Плата вытравлена, детали можно паять.
gizmo-board-stage-soldered = Детали запаяны.
gizmo-board-stage-burnt = [color=red]Плата сгорела.[/color]
gizmo-board-etch-quality = Качество травления: { $quality }%.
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

gizmo-os-booted = Оболочка готова. Команды: help, motd, ls, edit, blocks, play, disk.
gizmo-os-booting = Ещё грузится.
gizmo-os-not-found = Нет такой команды.
gizmo-os-editor = Редактор открыт. :help показывает команды Vim. i пишет, Esc выходит, :w имя сохраняет, :e имя грузит, :make проверяет.
gizmo-os-help = help, motd, ls, edit, blocks, play, disk, load имя, rm имя. В редакторе: :help :w :wq :e :make :make game :flash :flashcart :run :q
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
gizmo-case-arm-incompatible = Контроллер руки требует корпус манипулятора.
gizmo-over-budget = Пропущено событий или операций из-за перегрузки платы — { $count }.
gizmo-charge-armed = Заряд взведён!
gizmo-light-shared = Все светодиоды управляют одним источником света.
gizmo-disasm-title = GZ-4 · Дизассемблер
gizmo-disasm-stage = Трассировка { $stage } / { $total }
gizmo-disasm-input = x — память    0–9, A–F — R0    Enter — ввод    q — выход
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
    2  В зелёной зоне — ПКМ
    3  Во второй отпустите ЛКМ
gizmo-etch-window = Извлекайте плату в зелёной зоне от { $low } до { $high } %
gizmo-etch-early = { $percent } %   /   Идёт травление. Подождите до зелёной зоны.
gizmo-etch-lift = { $percent } %   /   Доставайте плату сейчас!
gizmo-etch-late = { $percent } %   /   Перетрав. Извлеките плату.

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
gizmo-robot-load-id = Вставить ID-карту для дверей
gizmo-robot-eject-id = Извлечь ID-карту для дверей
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
