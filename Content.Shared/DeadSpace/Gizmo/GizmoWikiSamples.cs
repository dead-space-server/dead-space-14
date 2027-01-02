// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

namespace Content.Shared.DeadSpace.Gizmo;

public static class GizmoWikiSamples
{
    public static readonly IReadOnlyDictionary<string, (string Source, string Layout)> Examples =
        new Dictionary<string, (string, string)>
    {
        ["lamp"] = ("""
            on press button1
              out light1 1
            end
            """, ""),
        ["delay"] = ("""
            on press button1
              out light1 1
              timer offlamp 5
            end

            on timer offlamp
              out light1 0
            end
            """, ""),
        ["toggle"] = ("""
            on start
              lit = 0
            end

            on press button1
              if lit == 0 then
                lit = 1
              else
                lit = 0
              end
              out light1 lit
            end
            """, ""),
        ["greet"] = ("""
            on scan
              say speaker1 "Привет, " + scanned
            end
            """, ""),
        ["order"] = ("""
            struct order title amount end
            enum phase idle ready end
            on start
              job = order("bread", 3)
              emit deliver(job.title, job.amount)
            end
            on event deliver(label, number) priority 2
              status = phase.ready
              result = label + str(number)
            end
            """, ""),
        ["shift"] = ("""
            on tick
              data = read(shift1,"time")
              note = read(shift1,"duration")
              if read(shift1,"evac") then
                note = str(read(shift1,"shuttle")) + " s"
              end
            end
            """, ""),
        ["visits"] = ("""
            on start
              visits = 0
              show display1 visits
            end

            on scan
              visits = visits + 1
              show display1 visits
            end
            """, ""),
        ["weapon"] = ("""
            on scan
              out light1 read(detector1, "weapon")
            end
            """, ""),
        ["voice"] = ("""
            on start
              write tts1 "voice" "male"
              say tts1 "Заступаю на дежурство!"
            end
            """, ""),
        ["patrol"] = ("""
            on point pointer1
              n = read(gps1, "count") + 1
              if read(pointer1, "tile") and n <= 3 then
                write gps1 "point" n
                if n == 3 then
                  drive motor1 patrol
                end
              end
            end
            """, ""),
        ["pressure"] = ("""
            on tick
              if read(atmos1, "delta") < -5 then
                show display1 "Давление падает"
              end
            end
            """, ""),
        ["average"] = ("""
            function average(a, b)
              total = a + b
              return total / 2
            end

            on start
              x = read(atmos1, "pressure")
            end
            on tick
              y = read(atmos1, "pressure")
              show display1 str(round(average(x, y)))
              x = y
            end
            """, ""),
        ["loop"] = ("""
            on start
              total = 0
              for n in set(1,2,2,3)
                if n == 3 then
                  continue
                end
                total = total + n
              end
            end
            """, ""),
        ["click"] = ("""
            on click "check"
              status = "OK"
            end
            """, ""),
        ["catch"] = ("""
            on start
              try
                raise("no cargo")
              catch
                reason = error
              end
            end
            """, ""),
        ["air"] = ("""
            on tick
              if read(air1,"ready") then
                level = round(read(air1,"oxygen"))
                data = str(round(read(air1,"pressure"))) + " kPa"
              else
                data = read(air1,"status")
                level = 0
              end
            end
            """, ""),
        ["siren"] = ("""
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
            """, ""),
        ["storeitem"] = ("""
            on point pointer1
              target pointed
              grab arm1
            end
            on grabbed arm1
              store arm1
            end
            on failed arm1
              show display1 read(arm1, "error")
            end
            """, ""),
        ["apply"] = ("""
            on press button1
              if read(arm1,"holding") then
                apply arm1
              else
                grab arm1
              end
            end
            """, ""),
        ["med"] = ("", """
            <screen theme="medical" gap="12">
              <style id="title" size="24" color="white"/>
              <style id="line" size="16" color="green"/>
              <style id="room" background="black" gap="6"/>
              <row background="blue">
                <heading style="title">Медблок</heading>
                <text style="line" align="right">Приём открыт</text>
              </row>
              <row gap="10">
                <column style="room">
                  <text>ОКНО 01</text>
                  <text style="line">Регистрация</text>
                  <text color="white">У входа</text>
                </column>
                <column style="room">
                  <text>ОКНО 02</text>
                  <text style="line" color="gold">Осмотр</text>
                  <text color="white">Направо</text>
                </column>
              </row>
              <column background="red">
                <heading color="red" size="18">Экстренная помощь</heading>
                <text color="white">Оставьте проход для санитара.</text>
              </column>
              <text align="center">Плановый приём по живой очереди</text>
            </screen>
            """),
        ["counter"] = ("""
            on start
              count = 0
              free = 10
              status = "Начало смены"
            end

            on click "add"
              count = min(10, count + 1)
              free = 10 - count
              status = "Приёмка"
            end

            on click "take"
              count = max(0, count - 1)
              free = 10 - count
              status = "Выдача"
            end
            """, """
            <screen theme="engineering" gap="12">
              <style id="big" color="white" size="27"/>
              <style id="tile" gap="4" background="black"/>
              <row background="gold">
                <heading size="21">Грузовой отсек</heading>
                <text align="right" color="white">СКЛАД 04</text>
              </row>
              <row gap="10">
                <column style="tile">
                  <text>ЯЩИКОВ</text>
                  <text style="big" value="{count}"/>
                </column>
                <column style="tile" background="green">
                  <text color="green">СВОБОДНО</text>
                  <text style="big" value="{free}"/>
                </column>
                <column style="tile" background="blue">
                  <text color="blue">МЕСТ</text>
                  <text style="big">10</text>
                </column>
              </row>
              <progress color="gold" value="{count}" max="10"/>
              <text size="16" color="white" value="{status}"/>
              <row>
                <button id="take">Забрали</button>
                <button id="add" color="green">Приняли</button>
              </row>
            </screen>
            """),
        ["delivery"] = ("""
            on start
              dest = "Выберите отдел"
              message = "Добавьте примечание"
            end

            on click "where"
              dest = input()
            end

            on click "note"
              message = input()
            end
            """, """
            <screen theme="station" gap="12">
              <style id="answer" color="white" size="18"/>
              <row background="green">
                <heading size="21">Доставка</heading>
                <text align="right">ЗАЯВКА / ЧЕРНОВИК</text>
              </row>
              <row>
                <column gap="6">
                  <text>КУДА ОТНЕСТИ</text>
                  <select id="where" options="Бар|Медблок|Склад"/>
                </column>
                <column gap="6">
                  <text>ЧТО ОТПРАВИТЬ</text>
                  <input id="note"/>
                </column>
              </row>
              <column background="blue">
                <text color="blue">ПОЛУЧАТЕЛЬ</text>
                <text style="answer" value="{dest}"/>
                <text color="blue">ГРУЗ</text>
                <text style="answer" value="{message}"/>
              </column>
              <text color="gold">Enter подтверждает ввод в поле note</text>
            </screen>
            """),
        ["pages"] = ("""
            on click "more"
              ok = page("cargo")
            end

            on click "back"
              ok = page("main")
            end
            """, """
            <screen mode="personal" theme="mono">
              <style id="title" color="gold" size="21"/>
              <style id="step" background="black" gap="4"/>
              <page id="main" gap="12">
                <heading style="title">Памятка смены</heading>
                <column background="blue">
                  <text color="blue">СКЛАД / ПРИЁМКА</text>
                  <text>Проверьте маркировку до разгрузки.</text>
                </column>
                <button id="more" color="green">Как сдать груз</button>
              </page>
              <page id="cargo" gap="12">
                <row background="gold">
                  <heading style="title">Приём груза</heading>
                  <text align="right">02 / 02</text>
                </row>
                <column style="step">
                  <text color="blue">01 / РАЗГРУЗКА</text>
                  <text size="17">Оставьте ящики у окна выдачи.</text>
                </column>
                <column style="step" background="green">
                  <text color="green">02 / ПОДПИСЬ</text>
                  <text size="17">Передайте накладную грузчику.</text>
                </column>
                <button id="back">Назад</button>
              </page>
            </screen>
            """),
        ["warehouse"] = ("""
            on start
              write wifi1 "channel" "cargo"
              write wifi1 "address" "store"
              write wifi1 "to" "hall"
              count = 0
              free = 10
              status = "Начало смены"
            end

            on click "add"
              count = min(10, count + 1)
              free = 10 - count
              status = "Приёмка"
            end

            on click "take"
              count = max(0, count - 1)
              free = 10 - count
              status = "Выдача"
            end

            on signal wifi1
              if signal == "check" then
                send wifi1 str(count)
              end
            end
            """, ""),
        ["hall"] = ("""
            on start
              write wifi1 "channel" "cargo"
              write wifi1 "address" "hall"
              write wifi1 "to" "store"
              count = "?"
              status = "Нет данных"
            end

            on click "refresh"
              status = "Ожидаю ответ"
              send wifi1 "check"
            end

            on signal wifi1
              if read(wifi1,"sender") == "store" then
                count = min(10, max(0, num(signal)))
                status = "Получен ответ от склада"
              end
            end
            """, """
            <screen mode="shared" tiles="2x1" wall="on" gap="12">
              <style id="value" size="28" color="white"/>
              <row background="blue">
                <heading size="21" color="white">Склад</heading>
                <text align="right" color="blue">КАНАЛ / cargo</text>
              </row>
              <row>
                <column background="green">
                  <text>ЯЩИКОВ НА СКЛАДЕ</text>
                  <text style="value" value="{count}"/>
                </column>
                <column background="black">
                  <text color="gold">ИСТОЧНИК</text>
                  <text style="value">store</text>
                </column>
              </row>
              <meter color="green" max="10" value="{count}"/>
              <text color="gold" value="{status}"/>
              <button id="refresh" color="green">Запросить остаток</button>
            </screen>
            """),
        ["bonus"] = ("""
            function bonus(n)
              return n * 2
            end
            """, ""),
    };
}
