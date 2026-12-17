# Building names

Virtual Silcton's eight landmark buildings were renamed so that the names work across languages:
a **made-up name** (the same in every language) plus a **building type** (translated) that matches
what the building looks like.

The made-up names (Bimo, Dapu, Kepa, Monu, Nuto, Pami, Semo, Toba) are two consonant-vowel
syllables, start with different letters, and avoid sounds that some languages lack or merge
(l/r, v, f, "ti", "tu", "di", "du", "si"), a final silent "e" in French, and real words in the
ten languages below (checked, not normed). In Russian, Chinese and Japanese they are transliterated.

**The data never change with the name or language.** The pointing task records
`targetBuildingIndex` (the # column); the ID column is the building's original Silcton name and
is the key used in the language files. Each session also records the names it showed
(`building_names` in `session_info/settings.json`).

| # | ID (original) | Original Silcton name | Building | English | Español | Français | Deutsch | Italiano | Português (Brasil) | Русский | Türkçe | 简体中文 | 日本語 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 0 | `batty_house` | Batty House | farm | Bimo Farm | Granja Bimo | Ferme Bimo | Bimo-Hof | Fattoria Bimo | Fazenda Bimo | Ферма Бимо | Bimo Çiftliği | 比莫农场 | ビモ農場 |
| 1 | `lynch_station` | Lynch Station | gas station | Dapu Gas Station | Gasolinera Dapu | Station-service Dapu | Dapu-Tankstelle | Distributore Dapu | Posto Dapu | Заправка Дапу | Dapu Benzin İstasyonu | 达普加油站 | ダプ・ガソリンスタンド |
| 2 | `harris_hall` | Harris Hall | factory | Kepa Factory | Fábrica Kepa | Usine Kepa | Kepa-Fabrik | Fabbrica Kepa | Fábrica Kepa | Фабрика Кепа | Kepa Fabrikası | 克帕工厂 | ケパ工場 |
| 3 | `harvey_house` | Harvey House | house | Monu House | Casa Monu | Maison Monu | Monu-Haus | Casa Monu | Casa Monu | Дом Мону | Monu Evi | 莫努住宅 | モヌの家 |
| 4 | `golledge_hall` | Golledge Hall | school | Nuto School | Escuela Nuto | École Nuto | Nuto-Schule | Scuola Nuto | Escola Nuto | Школа Нуто | Nuto Okulu | 努托学校 | ヌト学校 |
| 5 | `snow_church` | Snow Church | church | Pami Church | Iglesia Pami | Église Pami | Pami-Kirche | Chiesa Pami | Igreja Pami | Церковь Пами | Pami Kilisesi | 帕米教堂 | パミ教会 |
| 6 | `sauer_center` | Sauer Center | town hall | Semo Town Hall | Ayuntamiento Semo | Mairie Semo | Semo-Rathaus | Municipio Semo | Prefeitura Semo | Мэрия Семо | Semo Belediyesi | 塞莫市政厅 | セモ市役所 |
| 7 | `tobler_museum` | Tobler Museum | museum | Toba Museum | Museo Toba | Musée Toba | Toba-Museum | Museo Toba | Museu Toba | Музей Тоба | Toba Müzesi | 托巴博物馆 | トバ博物館 |

The eight diamond markers in the scenes keep their original names ("Batty diamond", ...), and the
original 3D sign lettering is still in the scenes (hidden while the task runs).

## Status of the translations

English is final. The other nine files (`Assets/StreamingAssets/Silcton-Strings/`) are drafts written
with Claude and marked as such in their `_note`: have a native speaker at the site check each before
use. Portuguese is Brazilian; Chinese is Simplified.
