// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

namespace Content.Shared.DeadSpace.Gizmo;

public static partial class GizmoExamples
{
    public const string BeaconProgram = """
        on press button1
          if read(siren1) then
            ok = siren("off")
          else
            ok = siren("medical","security",6)
          end
        end

        on tick
          lamps = read(siren1,"light")
          sound = read(siren1,"sound")
        end
        """;
    public const string BeaconPanel = """
        <screen theme="medical" mode="shared">
          <column>
            <heading>Санитар</heading>
            <text>Огни</text>
            <text value="{lamps}"/>
            <text>Сирена</text>
            <text value="{sound}"/>
          </column>
        </screen>
        """;

    public static readonly IReadOnlyDictionary<string, (string Source, string Layout)> Library =
        new Dictionary<string, (string, string)>
        {
            ["plotva"] = (PlotvaProgram, PlotvaPanel),
            ["locker"] = (LockerProgram, LockerPanel),
            ["flashlight"] = (FlashlightProgram, FlashlightPanel),
            ["kit"] = (KitProgram, KitPanel),
            ["gate"] = (GateProgram, GatePanel),
            ["lamp"] = (LampProgram, LampPanel),
            ["fill"] = (FillProgram, FillPanel),
            ["route"] = (RouteProgram, RoutePanel),
            ["transfer"] = (TransferProgram, TransferPanel),
            ["forge"] = (ForgeProgram, ForgePanel),
            ["line"] = (LineProgram, LinePanel),
            ["ship"] = (ShipProgram, ShipPanel),
            ["dispatch"] = (
            """
            on start
              ready = 1
              area = "Грузовой"
              jobs = "Склад|Утилизация|Ангар"
              entry = "Смена открыта"
              chosen = "Выберите пункт"
              picked = 0
            end
            on click "zone"
              area = input()
              if area == "Медблок" then
                jobs = "Приёмная|Хирургия|Химия"
              else
                jobs = "Склад|Утилизация|Ангар"
              end
              chosen = "Выберите пункт"
              picked = 0
            end
            on click "pick"
              chosen = input()
              picked = 1
            end
            on click "accept"
              entry = "В работе / " + chosen
              picked = 0
            end
            """,
            """
            <screen theme="medical" gap="10">
              <row background="blue">
                <heading size="20">Диспетчерская</heading>
                <lamp value="{ready}" color="green">Пост</lamp>
              </row>
              <tabs id="zone" options="Грузовой|Медблок" value="{area}"/>
              <row weights="2,1" gap="12">
                <column background="black">
                  <text>КУДА ОТПРАВИТЬ</text>
                  <list id="pick" value="{jobs}"/>
                </column>
                <column background="green">
                  <text color="green">ВЫБРАНО</text>
                  <text value="{chosen}" color="white"/>
                  <when value="{picked}">
                    <button id="accept" color="green">В работу</button>
                  </when>
                </column>
              </row>
              <log value="{entry}" lines="3" color="gold"/>
            </screen>
            """),
            ["remote"] = (
            """
            on start
              last = "Кликните по камере"
            end
            on click "drive"
              last = input()
              if last == "space:down" then
                send wifi1 "action"
              end
            end
            """,
            """
            <screen title="Пульт робота" skin="orbit" wall="off">
              <pilot id="drive" mode="robot" access="owner"/>
              <column background="black" access="owner">
                <row weights="2,3">
                  <text size="12" color="#69e1ca">ПОСЛЕДНИЙ ВВОД</text>
                  <text value="{last}" align="right" color="white"/>
                </row>
              </column>
            </screen>
            """),
            ["video"] = (
            """
            on start
              ok = led("green")
            end
            """,
            """
            <screen title="Видеосвязь" skin="phosphor" wall="on">
              <row>
                <heading size="18">Камера робота</heading>
                <text align="right" size="12">ОБЩИЙ ЭКРАН</text>
              </row>
              <camera/>
            </screen>
            """),
            ["pda"] = (
            """
            on start
              count = 0
              served = 0
            end
            on click "add"
              count = count + 1
            end
            on click "finish"
              if count > 0 then
                count = count - 1
                served = served + 1
              end
            end
            """,
            """
            <screen title="Счётчик заказов" skin="orbit" wall="off" gap="14">
              <row weights="7,4" gap="10">
                <column background="black" gap="16">
                  <text size="12" color="#69e1ca">ПУНКТ ВЫДАЧИ</text>
                  <heading size="26">Очередь заказов</heading>
                  <text>Отметьте выдачу после передачи заказа.</text>
                </column>
                <sprite source="GizmoCaseController" height="158"/>
              </row>
              <row gap="10">
                <column background="black">
                  <text size="12">В ОЧЕРЕДИ</text>
                  <readout value="{count}" size="24" unit="шт."/>
                </column>
                <column background="black">
                  <text size="12">ВЫДАНО</text>
                  <readout value="{served}" size="24" unit="шт."/>
                </column>
              </row>
              <row access="owner" gap="10">
                <button id="add" color="green">Новый заказ</button>
                <button id="finish">Выдать заказ</button>
              </row>
            </screen>
            """),
            ["pilot"] = (
            """
            on start
              write wifi1 "channel" "cargo"
              write wifi1 "address" "desk"
              write wifi1 "to" "cart"
              order = "Нет команд"
            end
            on click "drive"
              order = input()
              send wifi1 order
            end
            """,
            """
            <screen theme="engineering" gap="10">
              <row background="gold">
                <heading size="20">Пульт тележки</heading>
                <text align="right" color="white">БОРТ 04</text>
              </row>
              <row weights="2,1">
                <column background="black">
                  <text>ОДНА КОМАНДА</text>
                  <dpad id="drive"/>
                </column>
                <column background="blue">
                  <text color="blue">ОТПРАВЛЕНО</text>
                  <text value="{order}" size="20" color="white"/>
                  <text>Канал cargo</text>
                  <text>Адрес cart</text>
                </column>
              </row>
              <text>Приёмник должен обработать команду.</text>
            </screen>
            """),
            ["batch"] = (
            """
            on start
              qty = 5
              boxes = 0
              total = 0
              hint = "Введите число коробок и нажмите OK"
            end
            on click "qty"
              qty = num(input())
              total = qty * boxes
            end
            on click "adjust"
              qty = num(input())
              total = qty * boxes
            end
            on click "digits"
              if input() == "clear" then
                boxes = 0
                hint = "Сброшено"
              else
                if input() == "enter" then
                  hint = "Итого " + str(total) + " шт."
                else
                  if boxes < 100 then
                    boxes = boxes * 10 + num(input())
                    hint = "Проверьте количество"
                  end
                end
              end
              total = qty * boxes
            end
            """,
            """
            <screen theme="station" gap="8">
              <row background="green">
                <heading size="19">Комплектовщик</heading>
                <readout value="{total}" unit="шт." size="21"/>
              </row>
              <grid cols="2" gap="12">
                <column background="black">
                  <text>ШТУК В КОРОБКЕ</text>
                  <number id="qty" min="1" max="99"/>
                  <stepper id="adjust" value="{qty}" min="1" max="99"/>
                  <text color="gold">КОРОБОК</text>
                  <readout value="{boxes}" unit="шт." size="20"/>
                </column>
                <column background="blue">
                  <text color="blue">ЧИСЛО КОРОБОК</text>
                  <keypad id="digits" gap="4"/>
                </column>
              </grid>
              <text color="gold" value="{hint}"/>
            </screen>
            """),
            ["grid"] = (
            """
            on start
              data = "..."
              note = ""
              level = 0
            end
            on tick
              if read(grid1,"ready") then
                data = str(round(read(grid1,"generation") / 1000)) + " кВт"
                note = "Расход " + str(round(read(grid1,"load") / 1000)) + " кВт"
                level = round(read(grid1,"charge"))
              else
                data = read(grid1,"status")
                note = ""
                level = 0
              end
            end
            """,
            """
            <screen theme="engineering" mode="shared" tiles="3x2">
              <icon name="power"/><heading>СЕТЬ</heading>
              <text value="{data}"/>
              <text value="{note}"/>
              <meter value="{level}"/>
            </screen>
            """),
            ["air"] = (
            """
            on start
              data = "..."
              note = ""
              level = 0
            end
            on tick
              if read(air1,"ready") then
                data = str(round(read(air1,"pressure"))) + " кПа"
                note = str(round(read(air1,"temperature"))) + " C " + read(air1,"alarm")
                level = round(read(air1,"oxygen"))
              else
                data = read(air1,"status")
                note = ""
                level = 0
              end
            end
            """,
            """
            <screen theme="medical" mode="shared" tiles="3x2">
              <icon name="heart"/><heading>ВОЗДУХ</heading>
              <text value="{data}"/>
              <text value="{note}"/>
              <meter value="{level}"/>
            </screen>
            """),
            ["sec"] = (
            """
            on start
              data = "..."
              note = ""
            end
            on tick
              data = read(sec1,"code")
              if read(sec1,"ready") then
                note = read(sec1,"state")
                if read(sec1,"bolted") then
                  note = "Болты опущены"
                end
              else
                note = read(sec1,"status")
              end
            end
            """,
            """
            <screen theme="industrial" mode="shared" tiles="3x2">
              <icon name="lock"/><heading>ОХРАНА</heading>
              <text value="{data}"/>
              <text value="{note}"/>
            </screen>
            """),
            ["sci"] = (
            """
            on start
              data = "..."
              note = ""
            end
            on tick
              if read(sci1,"ready") then
                if read(sci1,"mode") == "data" then
                  data = "Данные " + str(read(sci1,"data"))
                else
                  data = "Очки " + str(read(sci1,"points"))
                end
                note = "Изучено " + str(read(sci1,"unlocked"))
              else
                data = read(sci1,"status")
                note = ""
              end
            end
            """,
            """
            <screen theme="mono" mode="shared" tiles="3x2">
              <icon name="robot"/><heading>НИО</heading>
              <text value="{data}"/>
              <text value="{note}"/>
            </screen>
            """),
            ["crew"] = (
            """
            on start
              data = "..."
              note = ""
            end
            on tick
              if read(crew1,"ready") then
                data = "Всего " + str(read(crew1,"total"))
                note = "НИО " + str(read(crew1,"count:Science"))
                if read(crew1,"unlimited:Science") then
                  note = note + " набор открыт"
                else
                  note = note + " мест " + str(read(crew1,"vacant:Science"))
                end
              else
                data = read(crew1,"status")
                note = ""
              end
            end
            """,
            """
            <screen theme="station" mode="shared" tiles="3x2">
              <icon name="ok"/><heading>ЭКИПАЖ</heading>
              <text value="{data}"/>
              <text value="{note}"/>
            </screen>
            """),
            ["shift"] = (
            """
            on start
              data = "..."
              note = ""
            end
            on tick
              data = read(shift1,"time")
              note = read(shift1,"duration")
              if read(shift1,"evac") then
                note = "Шаттл " + str(read(shift1,"shuttle")) + " с"
              end
            end
            """,
            """
            <screen theme="station" mode="shared" tiles="3x2">
              <icon name="arrow"/><heading>СМЕНА</heading>
              <text value="{data}"/>
              <text value="{note}"/>
            </screen>
            """),
        };
}
