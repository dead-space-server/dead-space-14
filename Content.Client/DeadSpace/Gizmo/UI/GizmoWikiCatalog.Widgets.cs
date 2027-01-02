// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

namespace Content.Client.DeadSpace.Gizmo.UI;

internal sealed partial class GizmoWikiCatalog
{
    private static string WidgetExample(string name, List<string> markup)
    {
        var example = name switch
        {
            "screen" => """
                <screen theme="medical" gap="6">
                  <heading>Медотсек</heading>
                  <row>
                    <icon name="heart" color="red"/>
                    <text>Пульс</text>
                    <readout value="{pulse}" unit="уд/мин"/>
                  </row>
                  <meter value="{pulse}" max="120" color="green"/>
                </screen>
                """,
            "page" => """
                <page id="main">
                  <heading>Приёмная</heading>
                  <button id="more">Показатели</button>
                </page>
                <page id="details">
                  <readout value="{pressure}" unit="кПа"/>
                  <button id="back">Назад</button>
                </page>
                """,
            "style" => """
                <style id="big" size="24" color="gold"/>
                <text style="big">Сектор B</text>
                <text>Грузовой отсек</text>
                """,
            "theme" => """
                <screen theme="medical" skin="orbit">
                  <heading>Состояние робота</heading>
                  <meter value="{charge}" max="100" color="green"/>
                  <button id="home">На базу</button>
                </screen>
                """,
            "mount" or "tiles" => """
                <screen mode="shared" tiles="2x1" wall="on">
                  <heading>Стыковочный узел</heading>
                  <text>Шаттл прибыл</text>
                </screen>
                """,
            "limits" => """
                <screen gap="6">
                  <text>Сообщение</text>
                  <input id="note"/>
                </screen>
                """,
            "network" => """
                <heading>Связь</heading>
                <lamp value="{power}" color="green">Wi-Fi</lamp>
                <button id="ping">Проверить связь</button>
                """,
            "pda" => """
                <screen title="Склад" mode="personal">
                  <heading>Доставка</heading>
                  <button id="order">Вызвать робота</button>
                </screen>
                """,
            "camera" => """
                <screen mode="shared">
                  <heading>Камера робота</heading>
                  <camera/>
                </screen>
                """,
            "verb" => """
                <verb id="status" icon="display">Проверить</verb>
                <text>Откройте меню ПКМ и выберите «Проверить».</text>
                """,
            "inspect" => """
                <inspect value="{level}" unit="%">Заряд</inspect>
                <readout value="{level}" unit="%"/>
                """,
            "number" or "min" => """
                <text>Температура</text>
                <number id="temp" min="-20" max="60" value="{temp}"/>
                """,
            "slider" => """
                <text>Яркость</text>
                <slider id="setpoint" max="100" value="{power}"/>
                """,
            "row" or "weights" => """
                <row weights="2,1" gap="6">
                  <button id="start" color="green">Пуск</button>
                  <button id="stop" color="red">Стоп</button>
                </row>
                """,
            "grid" or "cols" => """
                <grid cols="2">
                  <button id="one">Мостик</button>
                  <button id="two">Наука</button>
                  <button id="three">Склад</button>
                  <button id="four">Бар</button>
                </grid>
                """,
            "table" => """
                <table>
                  <row><text>Отсек</text><text>Давление</text></row>
                  <row><text>Шлюз</text><text>98 кПа</text></row>
                  <row><text>Зал</text><text>101 кПа</text></row>
                </table>
                """,
            "scroll" or "height" => """
                <scroll height="72">
                  <text>Мостик</text>
                  <text>Инженерный отсек</text>
                  <text>Научный отдел</text>
                  <text>Бар</text>
                </scroll>
                """,
            "chart" => """<chart value="{level}" max="16" color="blue"/>""",
            "input" => """
                <text>Позывной</text>
                <input id="name"/>
                """,
            "tabs" or "options" => """<tabs id="pick" options="Сводка|Задачи|Связь" value="{mode}"/>""",
            "sprite" => """
                <screen skin="orbit">
                  <sprite source="GizmoCaseController" height="96"/>
                </screen>
                """,
            _ => string.Join("\n", markup),
        };
        return example.StartsWith("<screen", StringComparison.Ordinal)
            ? example
            : "<screen>\n  " + example.Replace("\n", "\n  ") + "\n</screen>";
    }
}
