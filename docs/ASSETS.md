# Материалы TaktDex

[Главная](../README.md) · [Лицензия проекта](../LICENSE)

## Локальное распознавание руки

Сборка не меняет веса моделей. [build-android.ps1](../build-android.ps1) содержит точные адреса, версии и SHA-256. В APK входят следующие материалы Google.

- [MediaPipe Hands](https://github.com/google-ai-edge/mediapipe/tree/master/mediapipe/modules/hand_landmark) и [Palm Detection](https://github.com/google-ai-edge/mediapipe/tree/master/mediapipe/modules/palm_detection) — [hand_landmark_lite.tflite](https://storage.googleapis.com/mediapipe-assets/hand_landmark_lite.tflite) и [palm_detection_lite.tflite](https://storage.googleapis.com/mediapipe-assets/palm_detection_lite.tflite). [Лицензия MediaPipe](https://github.com/google-ai-edge/mediapipe/blob/master/LICENSE).
- [BlazeFace Short Range](https://ai.google.dev/edge/mediapipe/solutions/vision/face_detector) для локального определения присутствия. В сборке используется [модель float16, версия 1](https://storage.googleapis.com/mediapipe-models/face_detector/blaze_face_short_range/float16/1/blaze_face_short_range.tflite). Контрольная сумма закреплена в `build-android.ps1`.
- [TensorFlow Lite](https://github.com/tensorflow/tensorflow/tree/v2.14.0/tensorflow/lite) и API 2.14.0 из Maven Central. Лицензии поставщика сохранены внутри APK в `assets/TFLITE-LICENSE.txt` и `assets/TFLITE-API-LICENSE.txt`. [Apache License 2.0](https://www.apache.org/licenses/LICENSE-2.0).

Утилита Lightshot устанавливается отдельно. Её исполняемые файлы в TaktDex не входят.

## Живые фоны

[Исходники четырёх сцен](../tools/scenes) включают созданные с помощью ImageGen изображения и шейдеры GLSL. Эффекты дождя, снега, освещения и частиц рассчитываются при сборке роликов. Телефон воспроизводит готовый MP4 без звука. Каждый цикл длится 16 секунд при 24, 30 или 60 кадрах в секунду. Для каждой частоты шейдер рассчитывает собственные кадры.

Для локального рендера нужны Python 3.12, ModernGL, Pillow, imageio-ffmpeg, OpenGL 3.3 и FFmpeg с libx264. Запустите команды из корня проекта в PowerShell.

```powershell
python tools/scenes/render.py
.\tools\scenes\encode.ps1
python tools/scenes/render.py --60
.\tools\scenes\encode.ps1 -Fps 60
python tools/scenes/render.py --24
.\tools\scenes\encode.ps1 -Fps 24
```

Первый шаг создаёт исходные ролики в `build/scenes/masters`. Для проверки отдельных кадров добавьте `--stills`. При 30 кадрах/с кодировщик создаёт заставки в `build/scenes/posters`. Каждая пара команд даёт 12 файлов в `build/scenes/media`. Итого 36 MP4 и таблицы SHA-256 в `build/scenes/hashes.txt`, `hashes60.txt` и `hashes24.txt`. Если FFmpeg отсутствует в PATH, передайте путь параметром `-Ffmpeg`.

Результат зависит от GPU и кодировщика. Для выпуска с изменёнными роликами проверьте кадры, обновите заставки в `src/assets`, версию выпуска и контрольные суммы в [Scenes.cs](../src/Scenes.cs) перед сборкой подписанного пакета. Для работы готовой панели Python и FFmpeg не требуются.

В архивной «Орбите» 2.7 использовалась [Blue Marble, NASA Scientific Visualization Studio, ID 2915](https://svs.gsfc.nasa.gov/2915). Данные MODIS, визуализация Eric Sokolowsky, NASA/GSFC и NASA Earth Observatory. Лицензия на код TaktDex не распространяется на снимок NASA.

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

В [src/assets](../src/assets) находятся [знак TaktDex «Контакт»](../src/assets/taktdex.svg), кадры четырёх заставок и значки программ и сайтов. Для части веб-сервисов использованы контуры из [Simple Icons](https://github.com/simple-icons/simple-icons). Другие значки получены из приложений Windows и материалов соответствующих сервисов. Названия и логотипы обозначают доступные действия. Права на товарные знаки принадлежат их владельцам.

Снимки в [docs/images](images) показывают демонстрационную раскладку, вымышленное имя компьютера и тестовые показания. Данные для экрана телефона задаёт [demo.js](../tools/demo.js). Для предварительного просмотра выполните `.\tools\preview.ps1`.

Android SDK и Platform Tools устанавливаются отдельно и распространяются на собственных условиях.

## «Горизонт» для мониторов Windows

Оригинальная анимация TaktDex. Геометрия диска, искривление лучей, звёзды и свечение рассчитываются в [исходниках сцены](../tools/horizon/README.md). Ролики 4K и панорама публикуются отдельно в [выпуске 2.16.0](https://github.com/DMTRXEFMV/TaktDex/releases/tag/v2.16.0). Условия использования приведены в [лицензии проекта](../LICENSE).
