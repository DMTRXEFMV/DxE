# Материалы D×E

[Главная](../README.md) · [Лицензия проекта](../LICENSE)

## Живые фоны

[Исходники четырёх сцен](../tools/scenes) включают созданные с помощью ImageGen изображения и шейдеры GLSL. Эффекты дождя, снега, освещения и частиц рассчитываются при сборке роликов. Телефон воспроизводит готовый MP4 без звука. Каждый цикл длится 16 секунд при 30 кадрах в секунду.

Для локального рендера нужны Python 3.12, ModernGL, Pillow, imageio-ffmpeg, OpenGL 3.3 и FFmpeg с libx264. Запустите команды из корня проекта в PowerShell.

```powershell
python tools/scenes/render.py
.\tools\scenes\encode.ps1
```

Первый шаг создаёт исходные ролики в `build/scenes/masters`. Для проверки отдельных кадров добавьте `--stills`. Второй шаг создаёт заставки в `build/scenes/posters`, 12 файлов в `build/scenes/media` и таблицу SHA-256 в `build/scenes/hashes.txt`. Если FFmpeg отсутствует в PATH, передайте путь параметром `-Ffmpeg`.

Результат зависит от GPU и кодировщика. Для выпуска с изменёнными роликами проверьте кадры, обновите заставки в `src/assets`, версию выпуска и контрольные суммы в [Scenes.cs](../src/Scenes.cs) перед сборкой подписанного пакета. Для работы готовой панели Python и FFmpeg не требуются.

В архивной «Орбите» 2.7 использовалась [Blue Marble, NASA Scientific Visualization Studio, ID 2915](https://svs.gsfc.nasa.gov/2915). Данные MODIS, визуализация Eric Sokolowsky, NASA/GSFC и NASA Earth Observatory. Лицензия на код D×E не распространяется на снимок NASA.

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

В [src/assets](../src/assets) находятся знак D×E, кадры четырёх заставок и значки программ и сайтов. Для части веб-сервисов использованы контуры из [Simple Icons](https://github.com/simple-icons/simple-icons). Другие значки получены из приложений Windows и материалов соответствующих сервисов. Названия и логотипы обозначают доступные действия. Права на товарные знаки принадлежат их владельцам.

Снимки в [docs/images](images) показывают демонстрационную раскладку, вымышленное имя компьютера и тестовые показания. Данные для экрана телефона задаёт [demo.js](../tools/demo.js). Для предварительного просмотра выполните `.\tools\preview.ps1`.

Android SDK и Platform Tools устанавливаются отдельно и распространяются на собственных условиях.
