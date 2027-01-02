# Окно принтера исследовательских отчётов

research-printer-window-title = Печать исследований
research-printer-print = Напечатать отчёт
research-printer-server = Выбрать сервер
research-printer-cost = Цена клетки матрицы: [color=#3cc7c7]{$cost}[/color]
research-printer-experiment = [color={ $done ->
        [yes] #57c46f
       *[no] #e0a34f
    }]Эксперимент «{$name}»: {$count} из {$total}[/color]. {$description}
research-printer-condition = [color=#3cc7c7]  Условие:[/color] {$condition}

research-printer-subtitle = Лаборатория теоретической разработки - Реестр исследований
research-printer-tree-header = Дисциплины исследований
research-printer-detail-header = Технология
research-printer-search = Название технологии или предмета…
research-printer-count = Технологий в древе: {$n}
research-printer-legend-unlocked = Изучено
research-printer-legend-available = Доступно
research-printer-legend-locked = Закрыто

research-printer-detail-none = Выберите технологию в древе
research-printer-state-unlocked = ● Изучено
research-printer-state-available = ● Доступно к изучению
research-printer-state-locked = ● Закрыто

research-printout-content =
    { "[head=3]НАУЧНО-ИССЛЕДОВАТЕЛЬСКИЙ ОТДЕЛ[/head]" }
    
    { "[bold]Лаборатория теоретической разработки[/bold]" }
    
    Тема расчёта: [color=#3cc7c7]{$tech}[/color]
    Время печати: {$time}
    
    Настоящая распечатка содержит неизвестную комбинацию статистических данных, необходимую для верификации теоретической модели. Успешный результат позволит применить полученные знания для создания новых технологий.
    
    Исследователь:
    
    { "[italic]Место для подписей[/italic]" }
    
    