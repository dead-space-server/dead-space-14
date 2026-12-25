ent-MobLavalandLeporid = лепорид
    .desc = Огромный белошёрстный пёс с длинными ушами. Воздух вокруг него заметно теплее.
ent-MobLavalandLeporidPup = детёныш лепорида
    .desc = Комок белого пуха на четырёх лапах. Его родители наверняка где-то рядом.
ent-LavalandLeporidMeat = мясо лепорида
    .desc = Кусок бледного мяса, тёплый на ощупь. Оно, кажется, никогда не портится, а унатхи и кобольды хвалят его за то, что оно спасает от холода.
ent-LavalandLeporidPupMeat = мясо детёныша лепорида
    .desc = Маленький кусок бледного мяса, тёплый на ощупь. Оно, кажется, никогда не портится.
ent-LavalandLeporidHide = шкура лепорида
    .desc = Толстая белая шкура, всё ещё тёплая. Из трёх таких выйдет хорошая накидка.
    .suffix = Полный
ent-LavalandLeporidHide1 = { ent-LavalandLeporidHide }
    .desc = { ent-LavalandLeporidHide.desc }
    .suffix = Один
stack-lavaland-leporid-hide =
    { $amount ->
        [1] шкура лепорида
        [few] шкуры лепорида
       *[other] шкур лепорида
    }
ent-ClothingNeckLavalandLeporidCloak = накидка из шкуры лепорида
    .desc = Тяжёлая белая шкура, наброшенная на плечи. Она всё ещё хранит тепло прежнего хозяина.

lavaland-leporid-status-hostile = [color=#ff5c5c]Он проявляет враждебность к вам.[/color]
lavaland-leporid-status-wary = [color=gray]Он насторожен к вам.[/color]
lavaland-leporid-status-curious = [color=#ffe08a]Он проявляет интерес к вам.[/color]
lavaland-leporid-status-friendly = [color=#9be37a]Он благосклонен к вам.[/color]
lavaland-leporid-status-trusting = [color=lightblue]Он доверяет вам.[/color]
lavaland-leporid-shy = { CAPITALIZE(THE($target)) } не даёт себя погладить.
lavaland-leporid-no-pull = { CAPITALIZE(THE($target)) } вырывается: он ещё недостаточно вам доверяет.
alerts-lavaland-leporid-warmth-name = Тепло лепорида
alerts-lavaland-leporid-warmth-desc = Лепорид рядом и согревает вас.
lavaland-leporid-examine-loyal = Он уже предан кому-то другому.
lavaland-leporid-fed = { CAPITALIZE(THE($target)) } с аппетитом ест. { $status }
lavaland-leporid-ready = { CAPITALIZE(THE($target)) } подставляет голову и ждёт, когда вы его погладите.
lavaland-leporid-tamed = { CAPITALIZE(THE($target)) } трётся о вашу ногу. Теперь вы для него - вожак!
lavaland-leporid-left = { CAPITALIZE(THE($target)) } больше вам не верит и уходит.
lavaland-leporid-loyal = { CAPITALIZE(THE($target)) } берёт еду только у своего хозяина.
lavaland-leporid-grudge = { CAPITALIZE(THE($target)) } скалится: он помнит, как вы его ударили.
lavaland-leporid-full = { CAPITALIZE(THE($target)) } пока не хочет есть.
