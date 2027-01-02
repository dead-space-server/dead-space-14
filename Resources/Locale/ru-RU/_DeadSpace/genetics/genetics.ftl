genetics-title = Лаборатория морфогенетики
genetics-service = Сервисный интерфейс
genetics-no-subject = Камера пуста · поместите внутрь живого гуманоида или животное с совместимой формой
genetics-subject = Пациент: { $name }
genetics-load-meter = Нагрузка { $load } / { $limit }
genetics-listed-known = { $name }
genetics-listed-unknown = ○ { $name }
genetics-listed-active = ● { $name }
genetics-trait-detail = { $detail } Нагрузка: { $load }.
genetics-express = Активировать
genetics-print = Напечатать дозу
genetics-eject = Выпустить
genetics-ready = Камера готова.
genetics-unavailable = Операция сейчас недоступна.
genetics-expressed = Состав введён.
genetics-print-cooling = Принтер доз перезаряжается.
genetics-dose-printed = Одноразовая доза готова. Принтер перезаряжается.
genetics-dose-applied = Морфогенетический препарат введён.
genetics-guide-sequence-applied = Установлена эталонная раскладка ДНК из руководства.
genetics-dose-duplicate = У пациента уже есть этот признак.
genetics-print-form-syringe = Шприц формы
genetics-form-printed = Одноразовый шприц готов. Принтер перезаряжается.
genetics-form-failed = Не удалось применить ген формы. Доза осталась в шприце.
genetics-form-syringe-label = шприц формы · { $donor }
genetics-labeled-dose = морфогенетическая доза · локусы { $codes }
genetics-appearance = Морфология и пигментация
genetics-pigment = Применить цвет
genetics-shape = Изменить форму
genetics-pigment-invalid = Введите цвет из шести цифр RGB, например #A64F77, и выберите доступный слой тела.
genetics-no-hair = У пациента нет волос для окрашивания.
genetics-appearance-changed = Морфотип изменён.
genetics-shape-tall = Высокое и стройное
genetics-shape-broad = Низкое и широкое
genetics-shape-compact = Компактное
genetics-shape-heavy = Крупное
genetics-layer-hair = Волосы
genetics-layer-eyes = Глаза
genetics-layer-head = Голова
genetics-layer-chest = Туловище
genetics-layer-snout = Морда
genetics-layer-headtop = Уши или гребень
genetics-layer-headside = Боковые отростки
genetics-layer-tail = Хвост
genetics-layer-left-arm = Левая рука
genetics-layer-right-arm = Правая рука
genetics-layer-left-hand = Левая кисть
genetics-layer-right-hand = Правая кисть
genetics-layer-left-leg = Левая нога
genetics-layer-right-leg = Правая нога
genetics-layer-left-foot = Левая стопа
genetics-layer-right-foot = Правая стопа

job-title-scientist-geneticist = Генетик

ent-GeneticsWorkbench = морфогенетическая камера
    .desc = Капсула для анализа и изменения живых тканей. Управляется с подключённого терминала. Пациента можно извлечь вручную.
ent-GeneticsWorkbenchFlatpack = комплект морфогенетической камеры
    .desc = Комплект для сборки морфогенетической камеры на месте.
ent-GeneticsInjector = морфогенетическая доза
    .desc = Одноразовый аппликатор с морфогенетическим препаратом.
ent-GeneticsFormSyringe = морфогенетический шприц
    .desc = Одноразовый шприц с геном формы из донорской записи.
ent-GeneticsDebugGenomeSyringe = отладочный шприц генома
    .desc = Устанавливает адреса сегментов ДНК по эталону из руководства по генетике.
ent-GeneticsCovertInjector = { ent-BruteAutoInjector }
    .desc = { ent-BruteAutoInjector.desc }
ent-CrateGeneticsLaboratory = ящик морфогенетической лаборатории
    .desc = Комплекты капсулы и терминала, образцы приматов и инструкция по развёртыванию лаборатории.
ent-GeneticsFieldReference = памятка по морфогенетике
    .desc = Памятка по работе с импульсным излучателем и печати препаратов.

genetics-field-reference = [head=2]Памятка по морфогенетике[/head]
    Поместите пациента в камеру. В «Редакторе ДНК» выберите участок на спирали, знак и шаг. Сфокусированный луч точнее, но наводится дольше. Защитная одежда не блокирует импульс.
    Живую макаку можно превратить в человека. Введите ей суммарно 100 ед. нестабильного мутагена. Следите за лучевым уроном между инъекциями.
    { "[" }head=3]Ткань и совместимость[/head]
    Двигательная, покровная и висцеральная ткани делят нагрузку. У каждого гена есть родная ткань. Перенос в другую добавляет 2 нагрузки и сохраняет эффект гена.
    Каждая пара активных настроенных генов с положительной нагрузкой в одной ткани добавляет ещё 1. Два таких гена дадут +1, три дадут +3. Стандартные настройки и изолятор исключают ген из подсчёта пар.
    Пометка «Нужна кровь» относится к организму пациента. Ген работает у пациентов с кровеносной системой, способных истекать кровью. Для мягкотелых видов он недоступен. Образец донорской крови не требуется.
    Красный адрес рядом с диапазоном указывает на ген с сознаниями поглощённых жертв. Перейдите к этому диапазону и найдите красный участок.
    { "[" }head=3]Как задать условие[/head]
    У включённого гена меняйте B и C в редакторе. Ниже приведены шестнадцатеричные коды для исходной ткани и нейтрального регулятора.
    B задаёт режим. Код 00 включает ген постоянно, 01 при ранении, 02 при удушье, 03 при ударе током. Код 10 добавляет ручной переключатель на панель действий.
    Для остальных режимов сначала точно попадите импульсом по гену-источнику. Код 11 отвечает за темноту (сумеречные фоторецепторы), 12 за вакуум (кислородное депо), 13 за алкоголь (живая пивоварня), 20 за кофе (неутолимый голод), 21 за воду (аквафобия), 22 за критическое состояние (рубцовая недостаточность).
    Для срабатывания по событию выберите длительность в C. Код 00 даёт 8 с, код 04 даёт 20 с, а код 08 даёт 45 с. Прибавьте 10, чтобы скрыть признак до срабатывания. Например, B 01 и C 14 дают скрытый ген на 20 с после ранения. Найти закладку можно на вкладке «Состояние».
    { "[" }head=3]Перенос и лечение[/head]
    Сохраните геном в ячейку. Вид меняет тело и при смене расы добавляет 8 временной нагрузки. Внешность переносится между гуманоидами одного вида за 12 биомассы. Полный перенос также требует биомассу. Чистые дискеты есть в коробке из комплекта лаборатории. Чтобы считать ячейку, примените дискету к консоли.
    Повторная временная доза за 20 минут или курс на 20 минут и дольше могут закрепить ген. Сочетание разных доз повышает риск вредной мутации.
    Морфогенный каркас позволяет выращивать конечности по ДНК пациента. Рука и нога стоят по 10 биомассы, кисть и стопа стоят по 7. Их выращивают отдельно. Для обычной печати каркас не нужен.
    Примените свежую донорскую ткань к консоли с пациентом в камере. Привязка стоит 2 биомассы и предотвращает отторжение у этого пациента, в том числе при допустимой межвидовой пересадке. Ограничения на тип ткани сохраняются.
    Влейте лекарство в камеру. В «Состоянии» введите дозу от 1 до 100 и нажмите «Впрыснуть».
    { "[" }head=3]Генокрады[/head]
    При наличии поглощённых личностей нужный сегмент выделен красным. Найдите его импульсом, загрузите экстракт инфектора из заражённого мяса некроморфа и выберите личность. Извлечение доступно и после смерти генокрада. Перенос особого гена пациенту грозит превращением в некроморфа с вероятностью от 25 до 50 %.

genetics-manifest-regrowth = Края ран стягиваются под кожей.
genetics-manifest-letter = Ноги внезапно сводит, и шаг становится короче.
genetics-manifest-suture = Резкая боль расходится далеко за пределы раны.
genetics-manifest-false = Старые раны стягиваются и затягиваются. Под ними разгорается более глубокая боль.

genetics-contour = Изменить форму части тела
genetics-projected-load = После активации: { $load } / { $limit }

genetics-lineage-none = нет
genetics-lineage-motor = двигательный
genetics-lineage-dermal = покровный
genetics-lineage-visceral = висцеральный
genetics-lineage-fauna = зоологический
genetics-lineage-necrotic = некротический
genetics-archive-profile = Архив: { $donors } доноров · Профили: { $samples }
genetics-patient-profile = Совместимость: { $affinity } · Чувствительность: { $sensitivity } · Временная нагрузка: { $strain }
    Архив: { $donors } доноров · Профили: { $samples }
genetics-blood-missing = Терминалу нужен образец крови донора.
genetics-blood-mixed = В образце смешана кровь разных доноров или с разными генетическими данными.
genetics-blood-contaminated = В образце есть примесь. Терминалу нужен чистый образец одного донора.
genetics-duplicate-donor = Этот донор уже есть в архиве.
genetics-filed = Терминал добавил образец в архив станции.
genetics-grow = Вырастить в инкубаторе · 7 / 10 биомассы
genetics-culture-invalid = Выберите руку, кисть, ногу или стопу у органического гуманоида с подходящим строением.
genetics-culture-ready = Заказ принят соседним инкубатором. Срок выращивания до 60 секунд.
genetics-signal-missing = У пульта нет связанного пациента.
genetics-signal-failed = Признак удалён, ещё не готов или находится вне радиуса пульта.
genetics-signal-sent = Сигнал принят.
genetics-manifest-pressure = После приступа удушья по конечностям идёт холодная дрожь.
genetics-manifest-echo = Разряд прошёл, но жар под кожей нарастает.
genetics-manifest-seal = Конечности одновременно сводит, словно их тянет внутрь.

ent-GeneticsSignalTransmitter = карманный активатор
    .desc = Связан с дозой, напечатанной вместе с ним. Срабатывает после того, как признак находился в организме пятнадцать секунд.
ent-ActionGeneticsLight = Фотожелеза
    .desc = Включает живой свет. Длительное свечение повышает нагрузку.
ent-ActionGeneticsRepair = Шовное сокращение
    .desc = Стягивает кровоточащую рану и частично лечит механические повреждения.
ent-ActionGeneticsDischarge = Дуговой разряд
    .desc = Ближний разряд дуговой железы.
ent-ActionGeneticsFilter = Фильтрация
    .desc = Выводит часть яда и снижает радиационный урон.


genetics-profile-height = Рост
genetics-profile-build = Телосложение
genetics-tab-sequence = Секвенирование
genetics-tab-transfer = Хранение
genetics-console-transfer = Перенос генома
genetics-transfer-use = Применение генома
genetics-native-tissue = Родная ткань
genetics-edit-circuit = Править
genetics-drop-circuit = Убрать
genetics-unidentified = Локус { $index }
genetics-sample-barcode = Сигнатура { $code }
genetics-scan-genome = Сохранить
genetics-export-genome = Записать на дискету
genetics-clear-genome = Очистить
genetics-rewrite-genome = Перенести пациенту
genetics-transfer-appearance = Внешность
genetics-transfer-structural = Структурные локусы
genetics-transfer-full = Целый геном
genetics-record-detail = Донор: { $name } · Вид: { $species }
    Структурных локусов: { $traits }
genetics-buffer-label = { $index } · { $label }
genetics-buffer-empty = пусто
genetics-buffer-filled = запись
genetics-transfer-import-help = Дискета хранит всю ячейку. Чистые дискеты есть в комплекте лаборатории. Также подойдёт обычный диск исследований.
genetics-lineage-present = Обнаружена приобретённая наследуемая сигнатура. Полный перенос в сервисном режиме может её активировать.
genetics-record-unavailable = Перенос генома для этого пациента сейчас недоступен.
genetics-record-species = Сначала смените вид пациента на вид донора. Внешность можно перенести между гуманоидами одного вида.
genetics-record-empty = Выберите заполненную ячейку.
genetics-record-full = Все ячейки генома заняты.
genetics-record-captured = Запись сохранена.
genetics-record-cleared = Ячейка генома очищена.
genetics-record-exported = Ячейка записана на дискету.
genetics-record-imported = Запись с дискеты заняла первую свободную ячейку.
genetics-record-rewritten = Геном перенесён пациенту.
genetics-cassette-label = дискета генома · { $donor }

ent-GeneticsGenomeCassette = дискета генома
    .desc = Хранит одну запись из консоли морфогенетики.
genetics-dna = ДНК

genetics-slots = Ячейки памяти
genetics-storage-empty = Выберите ячейку и сохраните геном пациента.
genetics-print-graft = Наполнить шприц
genetics-apply-layer = Перенести пациенту · { $layer }
genetics-syringe-contents = Содержимое шприца · { $layer }
    Для пополнения вставьте пустой шприц.
genetics-restocked = Шприцы  { $syringes }     Дискеты  { $disks }
genetics-no-syringe = Вставьте в консоль пустой шприц.
genetics-no-disk = Вставьте чистую дискету генома или диск исследований в консоль.
genetics-trait-found = Найден признак · { $trait }
genetics-isolated = Найден ген · { $trait }. Его можно сохранить отдельно.
genetics-save-isolated = Сохранить только ген · { $trait }
genetics-blood-chemicals = Препараты в крови
genetics-blood-empty = Препаратов нет
genetics-reservoir = Смесь в капсуле · { $amount } из 100 унц.
genetics-reservoir-empty = Влейте лекарство из ёмкости или введите шприцем в капсулу.
genetics-reagent-amount = { $name } - { $amount } унц.
genetics-injection-dose = Доза, унц.
genetics-inject = Впрыснуть
genetics-inject-failed = Проверьте пациента и объём смеси. Доза не введена.
genetics-injected = Доза введена.
genetics-disk-count = Дискет { $count }
genetics-syringe-count = Шприцев { $count }
genetics-incubator-print-button = Вырастить
genetics-incubator-printed = Трансплантат готов - {$name}.
genetics-incubator-started = Выращивание начато.
genetics-transfer-species = Вид
genetics-mode-species = Меняет вид без копирования облика донора. Временная нагрузка при смене расы +8.
genetics-mode-appearance = Копирует внешность в пределах одного вида. Требует 12 единиц биомассы в инкубаторе.
genetics-mode-structural = Переносит признаки и анатомию. Дополнительные части тела требуют биомассы.
genetics-mode-full = Переносит вид, внешность и геном. Стоимость внешности и дополнительных частей тела складывается.
genetics-lock = Запереть
genetics-unlock = Отпереть
genetics-locked = Камера заперта. При потере питания замок откроется.
genetics-unlocked = Камера отперта.
ent-BoxGeneticsDisks = коробка чистых дискет генома
    .desc = Шесть чистых дискет для записи геномов. Вставьте дискету в консоль морфогенетики.

ent-MindRoleGeneticsRogueMouse = дикая мышь-качок
ent-MindRoleGeneticsStationMouse = станционная мышь-качок
ent-MindRoleGeneticsNecromorph = экспериментальный некроморф
ent-GeneticsGlandGlow = свечение фотожелезы
ent-GeneticHeatField = тепловая аура
ent-GeneticColdField = криоаура
ent-GeneticRadiationField = радиоактивная аура
ent-GeneticsBreweryFlame = вспышка пламени
