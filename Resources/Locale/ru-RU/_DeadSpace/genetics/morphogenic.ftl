genetics-genome-graft-ready = Шприц готов.
genetics-genome-graft-name = шприц · { $layer } · { $donor }
genetics-morphogenic-label = Локус { $index } · { $name }
genetics-morphogenic-warning = Риск превращения в некроморфа при переносе составляет 25-50%. Совместим только один такой ген.
genetics-morphogenic-dose-risk = риск некроморфной конверсии 25-50%
genetics-morphogenic-blade = Рука-клинок
genetics-morphogenic-blade-desc = Превратите свободную руку в органический клинок. Повторное применение вернёт руку.
genetics-morphogenic-carapace = Углеродный щит
genetics-morphogenic-carapace-desc = На 12 секунд вырастает панцирь. Он смягчает удары спереди, но замедляет движение.
ent-ActionGeneticsCarapace = { genetics-morphogenic-carapace }
    .desc = { genetics-morphogenic-carapace-desc }
genetics-morphogenic-thread = Жильная нить
genetics-morphogenic-thread-desc = Опутайте цель жилой, чтобы замедлить её на четыре секунды.
genetics-morphogenic-stomp = Тяжёлый шаг
genetics-morphogenic-stomp-desc = В радиусе 4 клеток замедлите всех вокруг на 52 % на 3 с. В пределах 2 клеток удар также оглушит на 1,2 с. Стены защищают.
genetics-morphogenic-screech = Пронзительный крик
genetics-morphogenic-screech-desc = Издайте пронзительный крик, чтобы оглушить окружающих.
genetics-living-brewery = Живая пивоварня
genetics-living-brewery-desc = Вы постоянно пьяны. Возьмите зажжённый предмет в любую руку, чтобы выдохнуть пламя.
genetics-plant-communion = Язык растений
genetics-plant-communion-desc = При осмотре лотка можно почувствовать потребности растения.
genetics-ash-pheromones = Феромоны фауны
genetics-ash-pheromones-desc = Обычная фауна Лаваленда перестаёт считать носителя добычей. Боссы сохраняют агрессию.
genetics-spirit-sense = Чувство призраков
genetics-spirit-sense-desc = Присутствие рядом духа ощущается как холод. Ревенант и вестник оставляют более сильный след.
genetics-sharp-eye = Зоркий глаз
genetics-sharp-eye-desc = С огнестрельным или лазерным оружием в активной руке удерживайте ПКМ в боевом режиме, чтобы видеть дальше в сторону курсора.
ent-StatusEffectGeneticBrewery = { ent-StatusEffectDrunk }
genetics-fire-source-needed = Нужен зажжённый предмет в руке.
genetics-plant-quiet = Растение молчит.
genetics-plant-sense = Вы чувствуете, чего просит { $plant }.
    { $water ->
        [1] Ему не хватает воды.
       *[0] Воды достаточно.
    } { $nutrient ->
        [1] В почве мало питания.
       *[0] Питания достаточно.
    } { $pest ->
        [1] Ему мешают вредители или сорняки.
       *[0] Соседи ему не мешают.
    } { $toxin ->
        [1] Почва его отравляет.
       *[0] Почва не причиняет ему вреда.
    }
genetics-spirit-near = Рядом прошёл холод, от которого стало не по себе.
genetics-spirit-strong = Из астрала тянется тяжёлый чужой след.
ent-ActionGeneticsFireBreath = Огненное дыхание
    .desc = Подожгите испарения живой пивоварни зажжённым предметом в руке.
