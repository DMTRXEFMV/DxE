# Безопасность и конфиденциальность

## Сообщить о проблеме

Воспользуйтесь [закрытой формой GitHub Security](https://github.com/DMTRXEFMV/DxE/security/advisories/new). Укажите версию или коммит, среду и наблюдаемое поведение. Исключите персональные данные, токены, ключи подписи и журналы Codex. Подробности уязвимости лучше оставить в закрытом сообщении до исправления.

Please use [private vulnerability reporting](https://github.com/DMTRXEFMV/DxE/security/advisories/new). Include the affected commit, environment and observed impact. Omit credentials, identifying details and raw session logs.

## Границы доверия

Панель предназначена для личного телефона и доверенного компьютера. Разрешение USB-отладки даёт компьютеру широкие возможности управления Android. Не подтверждайте этот запрос на чужих ПК.

Windows-программа слушает локальный адрес. Доступ со стороны Android идёт через ADB. Для запросов состояния и действий нужен токен сеанса, который приложение сохраняет в собственных настройках. Не публикуйте дампы командной строки, сеанса ADB и данные приложения.

Действия выполняются с правами текущего пользователя Windows. Добавляйте только проверенные программы, ярлыки и адреса. Отключайте телефон, когда оставляете рабочее место без присмотра.

## Данные

- В `%LOCALAPPDATA%\DxE` хранятся профили, пути к программам и картинкам, настройки игр и данные загрузчика. Резервные копии настроек тоже могут содержать личные данные.
- На телефон передаются имя ПК, время, названия кнопок, системные показатели, выбранные игровые данные и при запросе файл фона. У фотографий могут сохраняться исходные метаданные.
- Для страницы Codex программа читает локальные журналы и передаёт на панель только числовые показатели и отметки времени. В текущей реализации нет отправки статистики разработчику.
- Сайты открываются на ПК по действию пользователя. При выборе синхронизируемой папки переносом пакетов занимается настроенная на компьютере служба синхронизации.

## Code signing policy

The public source build does not provide an Authenticode signature or an official installer. The optional Windows updater verifies the package with a pinned RSA public key. This verifies the update package and does not establish a Windows publisher identity. Android development builds use a local signing key. CI builds the Android client without signing it.

Never commit private keys, passwords, release credentials, local configurations or signed packages. The [update tests](tests/ChannelTest.cs) use temporary keys. See [the update design](docs/ARCHITECTURE.md#обновления-windows) and [release plans](ROADMAP.md).
