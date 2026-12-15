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
- На телефон передаются имя ПК, время, названия и значки кнопок, домены веб-сайтов, системные показатели, выбранные игровые данные и при запросе файл фона. У фотографий могут сохраняться исходные метаданные.
- Для страницы Codex программа читает локальные журналы. На телефон по USB передаются числовые показатели, время, временные ключи карточек, состояние закрепления и заданные пользователем подписи. Заголовки из `session_index.jsonl` используются только в списке выбора на ПК. Пути и тексты запросов на панель не передаются. В текущей реализации нет отправки статистики разработчику.
- Сайты открываются на ПК по действию пользователя. По кнопке «Получить значок с сайта» редактор отдельно запрашивает `/favicon.ico` у выбранного HTTPS-сайта и сохраняет значок локально. При выборе синхронизируемой папки переносом пакетов занимается настроенная на компьютере служба синхронизации.

Установленная версия проверяет GitHub Releases при запуске, затем каждые шесть часов и по команде пользователя. Во время установки при отсутствии подходящего ADB загружается архив Platform Tools непосредственно с сайта Google. Сервисы могут видеть IP-адрес и сведения об HTTP-запросе. Профили, серийный номер телефона и содержимое локальных журналов в эти запросы не включаются.

После отказа установки APK на ПК может оставаться локальная отметка с хешем идентификатора телефона и номером APK. Она нужна, чтобы не повторять запрос при каждом подключении.

## Code signing policy

The Windows installer and executables have no Authenticode signature. The installed updater verifies the entire package with a pinned RSA-3072 public key. This protects subsequent updates and does not establish a Windows publisher identity for the initial installer. Download the installer only from the [official releases](https://github.com/DMTRXEFMV/DxE/releases). Android release builds use the original panel certificate. Android development builds use a separate local key. CI builds the Android client without signing it.

Never commit private keys, passwords, release credentials, local configurations or signed packages. The [update tests](tests/ChannelTest.cs) use temporary keys. See [the update design](docs/ARCHITECTURE.md#обновления-windows) and [release plans](ROADMAP.md).
