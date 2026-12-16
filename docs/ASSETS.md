# Материалы D×E

[Главная](../README.md) · [Лицензия проекта](../LICENSE)

## Живые фоны

[Исходники сцен](../tools/scenes) используют собственные шейдеры. Для «Орбиты» используется [Blue Marble, NASA Scientific Visualization Studio, ID 2915](https://svs.gsfc.nasa.gov/2915). Данные MODIS, визуализация Eric Sokolowsky, NASA/GSFC и NASA Earth Observatory. Свечение городов и рассвет смоделированы художественно. Снимок NASA не входит в лицензию на код D×E. NASA не участвует в разработке приложения.

Для локального рендера нужны Python 3.12, ModernGL, Pillow, imageio-ffmpeg и OpenGL 3.3. Сохраните [текстуру Земли](https://svs.gsfc.nasa.gov/vis/a000000/a002900/a002915/bluemarble-2048.png) как `build/scenes/earth.png`. Запустите `python tools/scenes/render.py build/scenes coast neon orbit north pulse --full`. Результат зависит от GPU и кодировщика. Официальные контрольные суммы находятся в [Scenes.cs](../src/Scenes.cs). Для использования готовой панели Python и FFmpeg не требуются.

## Шрифты

Windows и Android используют одни и те же файлы из [android/assets](../android/assets). В поставку входят статические варианты с насыщенностью 600 и внутренними именами с префиксом DXE. Тексты лицензий SIL Open Font License 1.1 лежат рядом со шрифтами.

| Семейство | Авторские права и условия |
| --- | --- |
| Manrope | [Manrope.txt](../android/assets/Manrope.txt) |
| Exo 2 | [Exo2.txt](../android/assets/Exo2.txt) |
| Roboto Condensed | [RobotoCondensed.txt](../android/assets/RobotoCondensed.txt) |
| JetBrains Mono | [JetBrainsMono.txt](../android/assets/JetBrainsMono.txt) |
| Orbitron | [Orbitron.txt](../android/assets/Orbitron.txt) |

## Значки и скриншоты

В [src/assets](../src/assets) находятся знак D×E, кадры пяти заставок и значки программ и сайтов. Для части веб-сервисов использованы контуры из [Simple Icons](https://github.com/simple-icons/simple-icons). Другие значки получены из приложений Windows и материалов соответствующих сервисов. Названия и логотипы обозначают доступные действия. Права на товарные знаки принадлежат их владельцам.

Снимки в [docs/images](images) показывают демонстрационную раскладку, вымышленное имя компьютера и тестовые показания. Данные для экрана телефона задаёт [demo.js](../tools/demo.js). Для предварительного просмотра выполните `.\tools\preview.ps1`.

Android SDK и Platform Tools устанавливаются отдельно и распространяются на собственных условиях.
