// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

namespace Content.Shared.DeadSpace.Gizmo;

public static partial class GizmoExamples
{
    private const string PlotvaProgram = """
        function sat()
        return read(motor1,"occupied")
        end
        function seatmode(word)
        if word=="лежа" or word=="лечь" then
        return "bed"
        elif word=="сидя" or word=="сесть" then
        return "chair"
        elif word=="авто" then
        return "auto"
        end
        return ""
        end
        function match(a,w)
        n=find(a,w)
        if n<1 then
        n=find(replace(replace(replace(replace(a,"ты","ти"),"вы","ви"),"р","в"),"л","в"),w)
        end
        if n<1 then
        n=find(replace(replace(a,"га","гаф"),"л","р"),w)
        end
        return n
        end
        function stopid(word)
        if sub(word,0,2)=="в " then
        word=sub(word,2)
        end
        idx=match(words,word)
        if idx<1 then
        idx=match(aliases,word)
        end
        if idx<1 then
        idx=match(lower(names),word)
        end
        if idx<1 then
        idx=find("-,1,2,3,4,5,6,7,8,9,10,11,12,13,14",word)
        end
        if idx<1 then
        idx=num(item("3,3,12,3,9,9,9,6,13,13",find("служба бесопасности,бесопасность,вывоз,стража,бумажник,окно бумажник,окно бумажника,кузнэцы,покрывалы,покрывала",word)))
        end
        return idx
        end
        function coords(n)
        return vector(num(item(xs,n)),num(item(ys,n)))
        end
        on start
        dark=0
        dest="Выберите остановку"
        mode=0
        drive motor1 stop
        xs = "-,-71.5,-29.5,-32.5,3.5,-6.5,-12.5,-48.5,-55.5,-32.5,-53.5,-36.5,-72.5,-51.5,-55.5"
        ys = "-,61.5,20.5,53.5,37.5,62.5,20.5,53.5,27.5,59.5,20.5,20.5,50.5,36.5,31.5"
        words="-,прибытие,мед,сб,нио,карго,инженеры,бар,общага,гп,церковь,крио,эвак,юристы,библиотека"
        names="-,Прибытие,Медицинский отдел,Служба безопасности,Научный отдел,Карго,Инженерный отдел,Бар,Общежитие,Окно главы персонала,Церковь,Криосон,Эвакуация,Юридический отдел,Библиотека"
        aliases="-,прибытия,медблок,безопасность,наука,снабжение,инженерный,бар,общежитие,окно гп,часовня,криосон,эвакуация,юрист,библиотеку"
        write mic1 "prefix" "п"
        write tts1 "voice" "female"
        write motor1 "seat" "auto"
        ad=0
        nap=time()+60
        msg=""
        ask=0
        task("Свободно. Жду здесь")
        lookid=0
        emit "look"
        end
        on event "look"
        if not eyes(item("normal,happy,sad,angry,surprise,sleep,love,alert,squint,blink",lookid)) then
        face(item("normal,happy,sad,angry,confused,sleep,happy,error,angry,confused",lookid))
        end
        end
        on hear mic1
        x=replace(replace(replace(lower(heard),","," "),"!",""),".","")
        repeat 2
        x=replace(replace(replace(x,"сс","с"),"рр","р"),"  "," ")
        x=replace(replace(replace(x,"шш","ш"),"жж","ж"),"зз","з")
        end
        if sub(x,6,1)!=" " or match("-,плотва",sub(x,0,6))<1 then
        stop
        end
        x=replace(replace(replace(sub(x,7)," клац клац","")," вуф-вуф","")," гав","")
        x=replace(x,"ё","е")
        rules="щщщ,щщ,черес,чевез,на басу,насад,вежа,вечь,давьше,пводовжай,режа,речь,дарьше,продоржай"
        k=0
        repeat count(rules)
        x=replace(x,item(rules,k),item("ч,ч,через,через,на базу,назад,лежа,лечь,дальше,продолжай,лежа,лечь,дальше,продолжай",k))
        k=k+1
        end
        order=x
        if sat() and not read(mic1,"passenger") then
        stop
        end
        emit "cmd"
        end
        on click "to"
        if mode==2 then
        drive motor1 stop
        mode=0
        end
        order=input()
        emit "cmd"
        end
        on click "pose"
        order=input()
        emit "cmd"
        end
        on click "stopride"
        order="стоп"
        emit "cmd"
        end
        on click "resume"
        order="дальше"
        emit "cmd"
        end
        on click "lights"
        if dark then
        order="маяки"
        else
        order="без маяков"
        end
        emit "cmd"
        end
        on event "cmd"
        if match("-,поехали",order)>0 then
        if mode==5 then
        order="дальше"
        elif mode!=2 then
        lookid=4
        emit "look"
        ask=1
        msg="Куда едем? Скажите, например, «Плотва мед»."
        if not sat() then
        msg="Садитесь и скажите, например, «Плотва мед»."
        end
        stop
        end
        elif sub(order,7,1)==" " and match("-,поехали",sub(order,0,7))>0 then
        order=sub(order,8)
        end
        if order=="маяки" then
        dark=0
        siren("amber","silent",10)
        stop
        elif order=="без маяков" or order=="бес маяков" or order=="бэз маяков" then
        dark=1
        siren("off")
        stop
        end
        emo=match("-,обычное лицо,улыбнись,грусти,злись,удивись,сон,любовь,тревога,прищурься,моргни",order)
        if order=="слись" then
        emo=4
        end
        if emo>0 then
        lookid=emo - 1
        nap=time()+60
        emit "look"
        stop
        end
        action=match("-,помаши,честь,танцуй,поклонись",order)
        if action>0 then
        if not emote(item("-,wave,salute,dance,bow",action)) then
        face("happy")
        end
        stop
        end
        if order=="стой" and not sat() then
        drive motor1 stop
        siren("off")
        mode=0
        ferry=0
        ad=0
        nap=time()+60
        msg=""
        task("Свободно. Жду здесь")
        lookid=1
        emit "look"
        stop
        end
        sendempty=not sat()
        if sendempty then
        if sub(order,0,7)!="подача " or mode==2 then
        stop
        end
        order=sub(order,7)
        end
        if order=="домой" or order=="на базу" or order=="назад" then
        order="прибытие"
        mode=3
        end
        pose=seatmode(order)
        if pose!="" then
        write motor1 "seat" pose
        stop
        end
        if order=="стоп" and mode==2 then
        drive motor1 stop
        siren("off")
        mode=5
        msg="Остановка по требованию."
        lookid=4
        emit "look"
        stop
        end
        if mode==5 and (order=="дальше" or order=="продолжай") then
        msg=""
        mode=2
        lookid=0
        emit "look"
        tries=0
        emit "go"
        stop
        end
        if mode==2 then
        stop
        end
        cut=len(order) - 5
        if cut>0 and sub(order,cut,1)==" " then
        pose=seatmode(sub(order,cut+1))
        if pose!="" then
        order=sub(order,0,cut)
        end
        end
        last=stopid(split(order," через ",0))
        if last<1 then
        stop
        end
        mid=0
        if contains(order," через ") then
        mid=stopid(split(order," через ",1))
        if mid<1 or mid==last or split(order," через ",2)!="" then
        stop
        end
        end
        destid=last
        via=mid
        drive motor1 stop
        if pose!="" then
        write motor1 "seat" pose
        end
        dest=item(names,destid)
        task("Рейс. "+dest)
        mode=2
        tries=0
        ferry=sendempty
        lookid=1
        emit "look"
        if via>0 then
        msg=dest+" через "+item(names,via)+". Поехали!"
        else
        msg=dest+". Поехали!"
        end
        emit "go"
        end
        on event "go"
        if mode!=2 then
        stop
        end
        turning=0
        goal=destid
        if via>0 then
        goal=via
        end
        if read(gps1,"gridx")>=-2 and read(gps1,"gridy")<52 and goal!=4 and num(item(ys,goal))>=49 then
        turning=1
        write gps1 "grid:4" vector(1.5,53.5)
        else
        write gps1 "grid:2" coords(goal)
        end
        if read(gps1,"result") then
        drive motor1 beacon
        timer limit 120
        else
        emit "problem"
        end
        end
        on arrive motor1
        if mode!=2 then
        stop
        end
        drive motor1 stop
        if turning or via>0 then
        if not turning then
        via=0
        end
        tries=0
        emit "go"
        stop
        end
        siren("off")
        mode=3
        task(dest+". Жду здесь")
        lookid=1
        emit "look"
        emote("bow")
        msg=dest+". Приехали! Хорошего дня."
        if ferry then
        msg=dest+". Плотва на месте!"
        end
        ferry=0
        ad=time()+20
        nap=time()+60
        end
        on tick
        speed=read(motor1,"speed")
        if mode==2 and not dark and read(siren1,"light")=="" then
        siren("amber","silent",10)
        end
        if not sat() and read(motor1,"seat")!="auto" then
        write motor1 "seat" "auto"
        end
        if (mode==2 or mode==5) and sat()==ferry then
        drive motor1 stop
        siren("off")
        mode=0
        ferry=0
        ad=time()+20
        ask=0
        nap=time()+60
        msg=""
        task("Свободно. Жду здесь")
        lookid=2
        emit "look"
        end
        if msg and read(tts1,"ready") then
        say tts1 msg
        msg=""
        stop
        end
        if mode==2 or mode==5 then
        stop
        end
        if mode==3 and not sat() then
        mode=0
        ask=0
        end
        if mode!=0 then
        stop
        end
        if sat() then
        if not ask then
        lookid=4
        emit "look"
        ask=1
        msg="Куда едем?"
        end
        stop
        end
        ask=0
        if time()>=nap then
        lookid=5
        nap=time()+3600
        emit "look"
        end
        if time()>=ad and read(tts1,"ready") then
        say tts1 "Бесплатное такси! Садитесь и скажите «Плотва мед»."
        ad=time()+20
        end
        end
        on lost motor1
        emit "problem"
        end
        on timer limit
        emit "problem"
        end
        on event "problem"
        if mode==2 then
        drive motor1 stop
        siren("off")
        tries=tries+1
        if tries<3 then
        timer retry 2
        elif ferry then
        mode=0
        ferry=0
        lookid=2
        msg="Путь закрыт. Жду здесь."
        task("Путь закрыт. Жду здесь")
        emit "look"
        else
        mode=5
        lookid=7
        emit "look"
        msg="Путь закрыт. Проверьте проход."
        end
        end
        end
        on timer retry
        if tries>0 and tries<3 and mode==2 then
        emit "go"
        end
        end
        """;

    private const string PlotvaPanel = """
        <screen title="Плотва · Loop" theme="station" mode="personal" accent="#5DDCC1" background="#102631">
          <column gap="8" access="passenger">
            <heading>Куда едем?</heading>
            <select id="to" options="прибытие|мед|сб|нио|карго|инженеры|бар|общага|гп|церковь|крио|эвак|юристы|библиотека"/>
            <row><text>Пункт назначения</text><text value="{dest}"/></row>
            <row><text>Скорость</text><readout value="{speed}" unit="м/с"/></row>
            <tabs id="pose" options="авто|сидя|лежа"/>
            <when value="{dark}" equals="1"><text color="gold">Маяки выключены</text></when>
            <when value="{dark}" equals="0"><text color="green">Маяки в пути</text></when>
            <notice value="{msg}"/>
          </column>
          <action id="lights" access="passenger" icon="light">Маяки</action>
          <when value="{mode}" equals="2"><action id="stopride" access="passenger" icon="motor">Остановиться</action></when>
          <when value="{mode}" equals="5"><action id="resume" access="passenger" icon="motor">Продолжить</action></when>
        </screen>
        """;

    private const string LockerProgram = """
        on event "issue"
          status="Выдано"
        end
        on event "stock"
          status="На складе"
        end
        on event "return"
          status="Возвращено"
        end
        """;

    private const string LockerPanel = """
        <screen title="Инструментальная" mode="personal">
          <heading>Склад смены</heading>
          <text>Нажмите на ячейку, чтобы выдать или вернуть инструмент.</text>
          <slot id="one" source="bay1" access="Engineering">Инженерный отдел</slot>
          <slot id="two" source="bay2" access="Medical">Медицинский отдел</slot>
          <notice value="{status}"/>
          <heading>Журнал выдачи</heading>
          <ledger/>
        </screen>
        """;

    private const string FlashlightProgram = """
        on event "pickup"
          out usb1 1
        end
        on event "drop"
          out usb1 0
        end
        on tick
          level=read(usb1,"charge")
        end
        """;

    private const string FlashlightPanel = """
        <screen><inspect value="{level}">Уровень питания</inspect></screen>
        """;

    private const string KitProgram = """
        on tick
          qty=read(usb1,"count")
          if read(usb1,"count:Brutepack")==0 then
            tip="Пополнить наборы от ушибов"
          else
            tip="Наборы от ушибов есть"
          end
        end
        """;

    private const string KitPanel = """
        <screen><inspect value="{qty}" unit="шт.">В сумке</inspect><inspect value="{tip}"/></screen>
        """;

    private const string GateProgram = """
        on click "open"
          door open
        end
        on click "close"
          door close
        end
        on tick
          pos=read(doorctl1,"state")
          status=read(doorctl1,"result")
        end
        """;

    private const string GatePanel = """
        <screen title="Шлюз" theme="engineering">
          <text value="{pos}"/>
          <row access="Engineering"><button id="open">Открыть</button><button id="close">Закрыть</button></row>
          <notice value="{status}"/>
          <inspect value="{pos}">Шлюз</inspect>
        </screen>
        """;

    private const string LampProgram = """
        on start
          out light1 1
          tint="#A8D9FF"
          level=65
          delay=1
          focus=0
          aim=90
          write light1 "color" tint
          write light1 "brightness" level*0.03
          write light1 "fade" delay
        end
        on click "delay"
          delay=num(input())
          write light1 "fade" delay
        end
        on click "focus"
          focus=num(input())
          if focus then
            write light1 "direction" aim
          else
            write light1 "direction" "center"
          end
        end
        on click "aim"
          aim=num(input())
          if focus then
            write light1 "direction" aim
          end
        end
        on click "tint"
          tint=input()
          write light1 "color" tint
        end
        on click "level"
          level=num(input())
          write light1 "brightness" level*0.03
        end
        """;

    private const string LampPanel = """
        <screen title="Свет">
          <heading>Освещение</heading>
          <palette id="tint" value="{tint}"/>
          <row><text>Яркость</text><readout value="{level}" unit="%"/></row>
          <slider id="level" max="100" value="{level}"/>
          <row><text>Переход</text><readout value="{delay}" unit="с"/></row>
          <slider id="delay" max="30" value="{delay}"/>
          <switch id="focus" value="{focus}">Направленный свет</switch>
          <when value="{focus}" equals="1">
            <readout value="{aim}" unit="°"/>
            <slider id="aim" max="359" value="{aim}"/>
          </when>
        </screen>
        """;

    private const string FillProgram = """
        on click "start"
          bottle=machine("tank")
          if bottle then
            status="filling"
          else
            status="removed"
          end
        end
        on click "cancel"
          status="idle"
        end
        on tick
          if status=="filling" then
            status=machine("fill",300,bottle)
          else
            pressure=machine("tank","pressure")
          end
        end
        """;

    private const string FillPanel = """
        <screen title="Заправка" mode="personal">
          <readout value="{pressure}" unit="кПа"/>
          <text value="{status}"/>
          <row access="Atmospherics">
            <button id="start" confirm="Подтвердить">Заправить до 300 кПа</button>
            <button id="cancel">Отмена</button>
          </row>
        </screen>
        """;

    private const string RouteProgram = """
        on start
          network("channel","ore")
          out port1 1
        end
        on tick
          ore=read(port1,"type")
          phase="Ожидание"
          if ore!="" then
            side="east"
            if contains(ore,"SteelOre") or contains(ore,"Coal") then
              side="north"
            end
            phase="Занято"
            if divert(side) then
              phase="Передано"
            end
          end
          publish("sort",phase)
        end
        """;

    private const string RoutePanel = """
        <screen><inspect value="{phase}">Сортировка</inspect></screen>
        """;

    private const string TransferProgram = """
        on tick
          if read(arm1,"busy") then
            stop
          end
          dir=read(arm1,"direction")
          if read(arm1,"holding") then
            if dir!="east" then
              out arm1 "east"
            else
              out arm1 "insert"
            end
          elif dir!="west" then
            out arm1 "west"
          else
            out arm1 "take"
          end
        end
        on grabbed arm1
          waiting=0
        end
        on released arm1
          waiting=0
        end
        on failed arm1
          waiting=read(arm1,"holding")
        end
        """;

    private const string TransferPanel = """
        <screen><inspect value="{waiting}">Ожидание приёмника</inspect></screen>
        """;

    private const string ForgeProgram = """
        on start
          network("channel","ore")
        end
        on tick
          if ready then
            ok=machine("batch","SheetSteel")
            ready=0
          else
            phase=machine("state","SheetSteel")
            if phase=="idle" then
              phase="Сырьё готово"
              ready=1
            elif phase=="missing:Coal" then
              phase="Нужен уголь"
            elif phase=="missing:RawIron" then
              phase="Нужна железная руда"
            elif phase=="blocked" then
              phase="Занят выход"
            elif phase=="running" then
              phase="Идёт плавка"
            elif phase=="waiting" then
              phase="В очереди"
            elif phase=="unavailable" then
              phase="Нет рецепта"
            else
              phase="Нет связи с печью"
            end
            publish("forge",phase)
          end
        end
        """;

    private const string ForgePanel = """
        <screen><inspect value="{phase}">Печь</inspect></screen>
        """;

    private const string LineProgram = """
        on start
          network("channel","ore")
          recipe="Wrench"
          which=0
          jobs=0
        end
        on click "request"
          if jobs==0 and not pending then
            jobs=1
          end
        end
        on tick
          if which==0 then
            sorting=fetch("sort")
          elif which==1 then
            forge=fetch("forge")
          else
            sent=fetch("shipped")
          end
          which=(which+1)%3
          if submit then
            submit=0
            if machine("batch",recipe) then
              pending=1
              jobs=0
              status="Задание принято"
            end
          elif which==1 then
            queued=machine("queue")
          elif which==2 then
            steel=machine("stock","Steel")
          else
            state=machine("state",recipe)
            if state=="idle" or state=="missing:Steel" then
              pending=0
              if state=="idle" then
                status="Готов"
                submit=jobs
              else
                status="Нужна сталь"
              end
            elif state=="blocked" then
              status="Заберите изделие"
            elif state=="waiting" then
              status="В очереди"
            elif state=="running" then
              status="Печать"
            elif state=="unavailable" then
              status="Нет рецепта"
            else
              status="Нет связи"
            end
          end
        end
        """;

    private const string LinePanel = """
        <screen title="Линия · Инструменты" mode="shared" theme="industrial">
          <heading>Промышленная линия</heading>
          <grid cols="2">
            <text>Сортировка</text><text value="{sorting}"/>
            <text>Плавка</text><text value="{forge}"/>
            <text>Фабрикатор</text><text value="{status}"/>
            <text>Заказов на плате</text><text value="{jobs}"/>
            <text>В станке</text><text value="{queued}"/>
            <text>Сталь</text><text value="{steel}"/>
            <text>Отгрузка</text><text value="{sent}"/>
          </grid>
          <button id="request" confirm="Заказать один ключ?">Гаечный ключ</button>
        </screen>
        """;

    private const string ShipProgram = """
        on start
          network("channel","ore")
        end
        on tick
          if flushing then
            if machine("flush") then
              delivered=delivered+1
              flushing=0
              publish("shipped",delivered)
            end
          elif machine("count")>0 then
            flushing=1
          end
        end
        """;

    private const string ShipPanel = """
        <screen><inspect value="{delivered}">Отправлено партий</inspect></screen>
        """;
}
