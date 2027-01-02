// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

namespace Content.Shared.DeadSpace.Gizmo.Arcade;

public static class GizmoStudioExamples
{
    public static readonly string Blackout = """
        :design
        theme doom
        tile P spawn east
        :map
        #############
        #......#....#
        #P.....S....X
        #......#....#
        #############
        :rules
        put cell 3 3 item battery
        put panel 5 3 button terminal
        wall seal 8 3
        lamp backup 3 3 210 90 amber
        lamp main 7 3 240 0 mint
        lamp alarm 11 3 240 0 red
        put sentry 11 3 guard crew_security
        enemy sentry 85 3 6 300 14 guard
        :script
        import tactics
        on start
          light all 23
          stage = 0
          task = "Подбери батарею"
        end
        on pickup cell
          stage = 1
          task = "Подойди к пульту и нажми E"
        end
        on use cell
          message "Нужен пульт"
        end
        on interact panel
          if stage == 1 then
            take cell
            stage = 2
            light main 100
            message "Питание есть"
            sound beep
            task = "Выстрели в стену перед пультом"
          end
        end
        on interact seal
          message "Подай питание и выстрели в стену"
        end
        on hit seal
          if stage == 2 then
            open seal
            light alarm 95
            stage = 3
            task = "Охранник проснулся"
            sound alarm
          end
        end
        on think sentry
          if sees then
            if retreat(selfhp) then
              behave sentry flee
              speed sentry 7
            else
              behave sentry hunt
            end
          end
        end
        on hit sentry
          score 5
        end
        on death sentry
          light alarm 0
          light all 80
          task = "Иди к выходу и нажми E"
        end
        :lib tactics
        function retreat(hp)
          return hp < 30
        end
        :endlib
        :hud
        <screen dock="top"><text value="{task}"/></screen>
        """.Replace("\r\n", "\n").Replace('\r', '\n');

    public static readonly string Scouts = """
        :design
        theme top
        cash 0
        camera 10 6 0
        goods powercell
        part scout actor crew_engineer 0 3
        part mast decor generator 0 1
        part pine decor plant 0 1
        part porter actor supplybot 0 5
        squad scout
        vision mast
        fog 4
        :map
        g.....#.~~~~~.....g.
        .g....#.~~~~~......g
        ..g...#.~~~~~###....
        ...g..#..~~~g.gggg..
        ....g.#...+++++++g..
        .....g#...+.#.gggg..
        ...####...+.#..g.~~~
        ~~..+++++++.#...~~~~
        ~~~~....g...#...~~~~
        ~~~~.....g..#...~~~~
        ~~~~......g.#....~~~
        :units
        scout 3 4 0
        scout 4 5 0
        scout 3 6 0
        mast 17 5 0
        pine 2 3 0
        pine 5 2 0
        pine 6 10 0
        pine 9 6 0
        pine 14 9 0
        pine 18 2 0
        pine 16 7 0
        porter 9 5 0
        :rules
        title Тихая долина
        goal script
        :script
        on start
          tip = "Выдели инженеров рамкой. ПКМ укажи генератор справа"
          pass = 0
          pathto 9 5 10 10
        end

        on select
          if squadsize > 0 then
            tip = "ПКМ по генератору. Отряд сам найдёт проход"
          else
            tip = "Зажми ЛКМ и обведи инженеров. Shift добавит к отряду"
          end
        end

        on order
          sound machine_beep 30
          tip = "Осмотри дорогу между скалами"
        end

        on tick
          if pass == 0 and visibleat(10,8) == 1 then
            pass = 1
            score 25
            checkpoint
            tip = "Перевал пройден. Дойди до генератора"
            sound fx_double_beep 40
          end
          if partat(16,5) == "scout" or partat(17,6) == "scout" or partat(17,4) == "scout" or partat(18,5) == "scout" then
            score 75
            sound win
            ending "Связь восстановлена!"
          end
        end
        :hud
        <screen dock="bottom" theme="engineering" gap="3">
          <row>
            <readout value="{squadsize}" unit=" / 3"/>
            <text value="{tip}"/>
          </row>
          <text>ЛКМ выделить. Shift добавить. ПКМ идти. Колесо меняет масштаб</text>
        </screen>
        """.Replace("\r\n", "\n").Replace('\r', '\n');

    public static readonly string TopBlank = """
        :design
        theme top
        cash 120
        camera 10 9 1
        goods ore rods gold apple
        part belt belt pipe 1 3
        part drill miner drill 8 10 0 1
        part forge processor autolathe 12 6 1 2
        part depot depot crate 4 1 2 0
        part fork split pipe 3 2
        part drone actor supplybot 6 5
        part tree decor plant 1 1
        part lamp decor light 1 1
        :map
        ................................
        ................................
        ................................
        ................................
        ................................
        ................................
        ................................
        ................................
        ................................
        ................................
        ................................
        ................................
        ................................
        ................................
        ................................
        ................................
        ................................
        ................................
        :units
        """.Replace("\r\n", "\n").Replace('\r', '\n');

    public static readonly string Factory = """
        :design
        theme top
        cash 120
        camera 10 9 1
        goods ore rods gold apple
        part belt belt pipe 1 3
        part drill miner drill 8 10 0 1
        part forge processor autolathe 12 6 1 2
        part depot depot crate 4 1 2 0
        part fork split pipe 3 2
        part drone actor supplybot 6 5
        part tree decor plant 1 1
        part lamp decor light 1 1
        :map
        #################~~~~~##########
        #...............~~~~~~~....g...#
        #...............~~~~~~~........#
        #.......g.......~~~~~~~........#
        #.......####....~~~~~~~........#
        #...............~~~~~~~........#
        #.oo.............~~~~~.........#
        #.oo..........#..g.............#
        #.oo..........#................#
        #..............................#
        #...++++++++++++......ooo......#
        ~~~~.................ooooog....#
        ~~~~~................ooooo.....#
        ~~~~~..g.............ooooo.....#
        ~~~~~................gooo......#
        ~~~~~..........................#
        ~~~~~..........................#
        ~~~~############################
        :units
        drill 4 8 0
        belt 5 8 0
        belt 6 8 0
        forge 8 8 0
        belt 9 8 0
        belt 10 8 0
        belt 11 8 1
        belt 11 9 0
        depot 12 9 0
        drone 5 11 0
        tree 6 5 0
        tree 7 12 0
        tree 14 6 0
        lamp 8 7 0
        lamp 12 8 0
        cargo 5 8 1
        :rules
        title Медная линия
        goal script
        :script
        on start
          task = "Поставь ленту в разрыв перед печью"
        end
        on built
          sound fx_metal_slam1 35
          if partat(7,8) == "belt" and turnat(7,8) == 0 then
            task = "Отгрузи 12 партий прутков"
          end
        end
        on sold
          sound fx_double_beep 40
        end
        on work drone
          if selfx == 16 then
            turn selfx selfy 2
          end
          if selfx == 5 then
            turn selfx selfy 0
          end
          moveunit selfx selfy turnat(selfx,selfy)
        end
        on delivery
          score batch * 10
          task = "Отгрузи 12 партий прутков"
          if delivered >= 12 then
            sound win
            ending "Заказ отправлен!"
          else
            sound fx_double_beep 35
            checkpoint
          end
        end
        on click line
          choose belt
        end
        on click mine
          choose drill
        end
        on click smelt
          choose forge
        end
        on click stock
          choose depot
        end
        on click split
          choose fork
        end
        :hud
        <screen dock="bottom" theme="engineering" gap="3">
          <row>
            <button id="line">1 Лента</button>
            <button id="mine">2 Бур</button>
            <button id="smelt">3 Печь</button>
            <button id="stock">4 Склад</button>
            <button id="split">5 Делитель</button>
          </row>
          <row>
            <text value="{task}"/>
            <readout value="{delivered}" unit="/ 12"/>
            <readout value="{cash}" unit=" кр."/>
          </row>
        </screen>
        """.Replace("\r\n", "\n").Replace('\r', '\n');

    public static readonly string King = """
        :design
        theme side
        :map
        ###################
        #.................#
        #.................#
        #.................#
        #.................#
        #.................#
        #.................#
        #.P.......===.....#
        ###################
        :rules
        title Подстанция
        stage yard
        global battery
        goal script
        put cell 6 8 item apple
        zone arch 16 6 3 3
        object lift 8 7 platform medibot 180
        :script
        on start
          task = "Возьми яблоко и иди направо"
          battery = 0
        end
        on pickup cell
          battery = 1
          task = "Вперёд! За воротами ждёт босс"
          sound fx_double_beep 65
          score 25
          checkpoint
        end
        on think lift
          if selfy == 7 then
            steer lift 8 5
          end
          if selfy == 5 then
            steer lift 8 7
          end
        end
        on enter arch
          travel core
        end
        :hud
        <screen dock="top"><text value="{task}"/></screen>
        :next
        :design
        theme side
        :map
        ###################
        #.................#
        #.................#
        #.................#
        #.................#
        #...===.....===...#
        #.................#
        #.P...............#
        ###################
        :rules
        title Сердце станции
        stage core
        global battery
        goal script
        object king 15 8 boss medibot 210
        enemy king 440 3 10 54 12 hunt
        object drone 15 4 flier medibot 75
        enemy drone 44 6 5 64 12 hunt
        hidden drone
        :script
        on start
          hp = 440
          phase = 1
          speech = "Посторонним вход запрещён!"
          if battery == 1 then
            armor 40
          end
        end
        on think king
          if ticks % 40 == 12 then
            speech = "Прыгай!"
            sound fx_metal_slam1 75
            attack king shockwave 800 14
          end
          if ticks % 40 == 32 then
            if phase == 1 then
              attack king projectile 800 12
              sound spell_fireball 70
            else
              attack king beam 800 18
              sound gun_laser 80
            end
          end
        end
        on hit king
          hp = selfhp
          if selfhp > 0 and selfhp <= 220 and phase == 1 then
            phase = 2
            speech = "Дрон, ко мне!"
            shield king 2
            summon drone
            jump king 8
            sound fx_teleport_arrival 70
          end
        end
        on death king
          sound fx_explosion_small1 80
          if battery == 1 then
            ending "Станция спасена. Яблоко твоё!"
          else
            ending "Станция спасена. Обед пропущен!"
          end
        end
        :hud
        <screen dock="top">
          <row background="red">
            <heading size="18" color="gold">МЕДИБОТ IX</heading>
            <readout value="{hp}" unit="/ 440" align="right"/>
          </row>
          <progress value="{hp}" max="440"/>
          <text align="center" value="{speech}"/>
          <row>
            <text>Здоровье</text><readout value="{health}"/>
            <text>Броня</text><readout value="{armor}"/>
            <text>Патроны</text><readout value="{ammo}"/>
          </row>
        </screen>
        """.Replace("\r\n", "\n").Replace('\r', '\n');

    public static readonly string Platforms = """
        :design
        theme side
        skin guard medibot
        :map
        ################################
        #..............................#
        #..............................#
        #.......$......................#
        #......===.................+$..X
        #..............$.$........=====#
        #...$$........====......$......#
        #..====.....$.........====.....#
        #....$....===..................#
        #.P....BE..~~~~~~..^...W.A..E..#
        ################################
        :rules
        zone hall 14 2 6 8
        :script
        on enter hall
          fx sparks 17 6
          sound beep
          score 50
        end
        """.Replace("\r\n", "\n").Replace('\r', '\n');

    public static readonly string Sample = """
        :design
        theme doom
        tile P spawn east
        :map
        ###################
        #.......#.........#
        #..##...#...###...#
        #..##...#.....#...#
        #.......#..A..#...#
        #.P.....D.....D...X
        #.......#.....#...#
        #..##...#..W..#...#
        #..##...#...###...#
        #.......#.........#
        ###################
        :rules
        zone lab 10 2 4 9
        door gate 9 6 pass
        door lift 15 6
        put doc 5 6 npc medibot
        put pass 7 3 key gold
        put aid 4 7 potion medkit
        put panel 12 3 button terminal
        put hunter 12 9 guard bear
        put cargo 7 9 decor crate
        enemy hunter 50 2 4 330 12 guard
        hidden hunter
        weapon 2 25 3 48 -
        anim panel use battery terminal
        :script
        on start
          task = "ACCESS"
          lock lift
          light lab 42
          message "E / MEDIBOT"
        end
        on interact doc
          switch task
          case "ACCESS"
            message "PASS / X7 Y3"
          case "POWER"
            message "TERMINAL / X12 Y3"
          else
            message "EXIT / X19 Y6"
          end
        end
        on pickup pass
          task = "POWER"
          message "PASS OK / E GATE"
          sound pickup
        end
        on enter lab
          message "F / LIGHT"
        end
        on interact panel
          if task == "POWER" then
            task = "EXIT"
            score 100
            light lab 100
            spawn hunter
            open lift
            sound alarm
            message "EXIT OPEN"
          end
        end
        :hud
        <screen><column><text value="{task}"/><progress value="{health}" max="100"/></column></screen>
        """.Replace("\r\n", "\n").Replace('\r', '\n');


    public static readonly string Sudoku = """
        on start
          clues = ".165...829..3...46....4...774...38612.386....6.1.7.9231..6.4....792...5...4....1."
          solution = "416597382957382146832146597745923861293861475681475923128654739379218654564739218"
          puzzle = clues
          chosen = -1
          status = "Выбери пустую клетку"
          filled = 36
        end
        on click board
          if sub(clues, uicell, 1) == "." then
            chosen = uicell
            status = "Строка " + uiy + ", столбец " + uix
          else
            chosen = -1
            status = "Эту цифру менять нельзя"
          end
        end
        on click pad
          if uivalue == "enter" then
            if puzzle == solution then
              status = "Решено!"
              score 100
              win
            else
              status = "Заполни остальные клетки"
              if filled == 81 then
                status = "В решении есть ошибка"
              end
            end
          elif chosen >= 0 then
            digit = uivalue
            if digit == "clear" or digit == "0" then
              digit = "."
            end
            if sub(puzzle, chosen, 1) == "." then
              filled = filled + 1
            end
            if digit == "." then
              filled = filled - 1
            end
            puzzle = sub(puzzle, 0, chosen) + digit + sub(puzzle, chosen + 1)
            status = "Заполнено " + filled + " из 81"
            if puzzle == solution then
              status = "Решено!"
              score 100
              win
            end
          end
        end
        :hud
        <screen dock="full" theme="medical" gap="6">
          <row background="blue">
            <heading size="22" color="gold">СУДОКУ</heading>
            <readout value="{filled}" unit="/ 81" align="right" size="18"/>
          </row>
          <progress value="{filled}" max="81"/>
          <cells id="board" cols="9" rows="9" group="3" value="{puzzle}" fixed="clues" selected="chosen"/>
          <text align="center" value="{status}" size="15"/>
          <keypad id="pad"/>
        </screen>
        """.Replace("\r\n", "\n").Replace('\r', '\n');

    public static readonly string Snake = """
        on start
          field = ".........................................112...3...................................................."
          body = "414243"
          head = 43
          food = 47
          dir = 1
          turn = 1
          waittime = 0
          running = 0
          info = "Нажми стрелку или выбери направление"
        end
        on press left
          running = 1
          if dir != 1 then
            turn = -1
          end
        end
        on press right
          running = 1
          if dir != -1 then
            turn = 1
          end
        end
        on press up
          running = 1
          if dir != 10 then
            turn = -10
          end
        end
        on press down
          running = 1
          if dir != -10 then
            turn = 10
          end
        end
        on click pad
          running = 1
          if uivalue == "stop" then
            running = 0
            info = "Пауза"
          elif uivalue == "left" and dir != 1 then
            turn = -1
          elif uivalue == "right" and dir != -1 then
            turn = 1
          elif uivalue == "up" and dir != 10 then
            turn = -10
          elif uivalue == "down" and dir != -10 then
            turn = 10
          end
        end
        on tick
          if running == 1 then
            waittime = waittime + 1
            if waittime >= 3 then
              waittime = 0
              dir = turn
              dest = head + dir
              if dir == 1 and head % 10 == 9 then
                dest = head - 9
              elif dir == -1 and head % 10 == 0 then
                dest = head + 9
              end
              dest = (dest + 100) % 100
              field = sub(field, 0, head) + "1" + sub(field, head + 1)
              if dest != food then
                tail = num(sub(body, 0, 2))
                body = sub(body, 2)
                field = sub(field, 0, tail) + "." + sub(field, tail + 1)
              end
              if sub(field, dest, 1) == "1" then
                info = "Столкновение с хвостом"
                lose
              else
                head = dest
                body = body + sub(str(head + 100), 1)
                field = sub(field, 0, head) + "2" + sub(field, head + 1)
                info = "Набери 20 очков"
                if head == food then
                  score 1
                  if len(body) >= 46 then
                    info = "Победа!"
                    win
                  else
                    food = floor(rand(0, 100)) % 100
                    while sub(field, food, 1) != "."
                      food = (food + 1) % 100
                    end
                    field = sub(field, 0, food) + "3" + sub(field, food + 1)
                  end
                end
              end
            end
          end
        end
        :hud
        <screen dock="full" theme="engineering" gap="5">
          <row background="green">
            <heading color="green" size="22">ЗМЕЙКА</heading>
            <readout value="{score}" align="right" unit="/ 20"/>
          </row>
          <cells id="arena" cols="10" rows="10" tiles="mint,gold,apple" value="{field}"/>
          <text align="center" value="{info}"/>
          <dpad id="pad"/>
        </screen>
        """.Replace("\r\n", "\n").Replace('\r', '\n');

    public static readonly string Dashboard = """
        <screen dock="bottom" theme="industrial" gap="4">
          <row background="blue">
            <readout color="green" value="{health}" unit="HP" size="18"/>
            <readout color="blue" value="{armor}" unit="БРОНЯ" size="18"/>
            <readout color="gold" value="{ammo}" unit="БК" size="18"/>
            <readout value="{kills}" unit="ЦЕЛЕЙ" size="18"/>
          </row>
          <progress value="{health}" max="100"/>
          <text value="{message}"/>
        </screen>
        """.Replace("\r\n", "\n").Replace('\r', '\n');

    public static readonly string Rescue = """
        :design
        theme doom
        tile P spawn east
        :map
        #############
        #......#....#
        #......#....#
        #.P....D....#
        #......#....#
        #......#....#
        #############
        :rules
        goal script
        door ward 8 4
        weapon 2 1 4 0 ducky
        put kit 5 3 item medkit
        put doctor 5 5 npc crew_doctor
        put patient 11 4 npc corgi
        put leftdesk 7 3 decor cloning
        put rightdesk 7 5 decor cloning
        put flowers 12 3 decor plant
        put food 12 5 decor sandwich
        lamp alarm 7 4 220 100 red
        lamp clinic 4 4 240 80 blue
        lamp ready 7 4 250 0 mint
        lamp warm 11 4 240 95 amber
        :script
        on start
          lock ward
          light all 42
          stage = 0
          task = "Подбери аптечку и отнеси её врачу"
        end
        on pickup kit
          stage = 1
          sound pickup
          score 25
          task = "Подойди к врачу и нажми E"
        end
        on interact doctor
          if stage == 0 then
            task = "Аптечка рядом. Подойди к ней вплотную"
          elif stage == 1 then
            take kit
            stage = 2
            open ward
            light alarm 0
            light ready 100
            sound beep
            score 25
            task = "Шлюз открыт. Отдай Иану уточку (E)"
          end
        end
        on interact patient
          if stage == 2 then
            task = "Иан спасён!"
            stage = 3
            score 50
            sound win
            win
          end
        end
        :hud
        <screen dock="bottom" theme="medical" gap="4">
          <row background="blue">
            <heading color="gold" size="18">СПАСТИ ИАНА</heading>
            <readout value="{stage}" unit="/ 3" align="right" size="18"/>
          </row>
          <progress value="{stage}" max="3"/>
          <text align="center" value="{task}"/>
        </screen>
        """.Replace("\r\n", "\n").Replace('\r', '\n');

    public static readonly string Picnic = """
        :design
        theme side
        skin player hamster
        :map
        ###################
        #.................#
        #.................#
        #.................#
        #.................#
        #.......====......#
        #.................#
        #...====....======#
        #.P....~~~~~~.....#
        ###################
        :rules
        goal script
        put first 6 7 item apple
        put second 10 5 item cherry
        put third 15 7 item grape
        put chef 17 7 npc crew_chef
        zone diner 16 6 3 2
        :script
        on start
          fruit = 0
          task = "Собери яблоко, вишню и виноград"
        end
        on pickup first
          fruit = fruit + 1
          if fruit == 3 then
            task = "Беги к повару справа!"
          end
          score 25
          sound pickup
          fx stars 6 7
        end
        on pickup second
          fruit = fruit + 1
          if fruit == 3 then
            task = "Беги к повару справа!"
          end
          score 25
          sound pickup
          fx stars 10 5
        end
        on pickup third
          fruit = fruit + 1
          if fruit == 3 then
            task = "Беги к повару справа!"
          end
          score 25
          sound pickup
          fx stars 15 7
        end
        on leave diner
          if fruit < 3 then
            task = "Собери яблоко, вишню и виноград"
          end
        end
        on enter diner
          if fruit == 3 then
            task = "Заказ доставлен!"
            score 25
            sound win
            win
          else
            task = "Не хватает фруктов. Вернись за ними"
          end
        end
        :hud
        <screen dock="bottom" theme="engineering" gap="4">
          <row background="green">
            <heading size="18" color="gold">КОСМОПИКНИК</heading>
            <readout value="{fruit}" unit="/ 3" align="right"/>
          </row>
          <text align="center" value="{task}"/>
          <progress value="{health}" max="100"/>
        </screen>
        """.Replace("\r\n", "\n").Replace('\r', '\n');

    public static readonly string Pairs = """
        on start
          pool = "112233445566778811223344556677881122"
          deck = ""
          while len(pool) > 0
            pos = floor(rand(0, len(pool))) % len(pool)
            deck = deck + sub(pool, pos, 1)
            pool = sub(pool, 0, pos) + sub(pool, pos + 1)
          end
          field = deck
          matched = 0
          moves = 0
          first = -1
          playing = 0
          info = "Запомни зверей и нажми «Спрятать»"
        end
        on click cover
          if playing == 0 then
            playing = 1
            hidden = "999999999999999999999999999999999999"
            field = hidden
            info = "Открывай по две коробки"
          else
            field = hidden
            first = -1
            info = "Выбери первую коробку"
          end
        end
        on click pets
          if playing == 1 and sub(hidden, uicell, 1) == "9" and first != uicell then
            if first < 0 then
              field = hidden
            end
            pet = sub(deck, uicell, 1)
            field = sub(field, 0, uicell) + pet + sub(field, uicell + 1)
            if first < 0 then
              first = uicell
              info = "Найди такого же зверя"
            else
              moves = moves + 1
              if sub(deck, first, 1) == pet then
                matched = matched + 1
                score 10
                hidden = field
                info = "Пара нашлась!"
                if matched == 18 then
                  info = "Все звери нашли себе пару!"
                  win
                end
              else
                info = "Разные! Выбери новую коробку"
              end
              first = -1
            end
          end
        end
        :hud
        <screen dock="full" theme="engineering" gap="6">
          <row background="blue">
            <heading size="22" color="gold">ЗООПАРЫ</heading>
            <readout value="{matched}" unit="/ 18" align="right"/>
          </row>
          <progress value="{matched}" max="18"/>
          <cells id="pets" cols="6" rows="6" tiles="fox,pig,cat,goat,crab,penguin,corgi,cow,crate" value="{field}"/>
          <text align="center" value="{info}"/>
          <row>
            <button id="cover">Спрятать</button>
            <text align="right">Попытки</text>
            <readout value="{moves}" align="right"/>
          </row>
        </screen>
        """.Replace("\r\n", "\n").Replace('\r', '\n');
}
