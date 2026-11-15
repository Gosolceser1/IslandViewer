import re

p = r"C:\Users\vadim\Desktop\IslandEditor-Old\mods\serp-cheat-keybinds-notifications\build.py"
s = open(p, encoding="utf-8").read()

new_marker = '''MARKER = {
    "texts_brazilian.xml": ("Selecionado.", "Ação principal executada.", "Ação alternativa executada.",
                            "Nenhuma ação alternativa disponível.",
                            "Nada foi executado. Pressione Alt+V para executar a ação principal.",
                            "O cheat não foi executado."),
    "texts_english.xml": ("Selected.", "Primary action executed.", "Alternate action executed.",
                          "No alternate action is available.",
                          "Nothing was executed. Press Alt+V to run the primary action instead.",
                          "The cheat was not executed."),
    "texts_french.xml": ("Sélectionné.", "Action principale exécutée.", "Action alternative exécutée.",
                         "Aucune action alternative disponible.",
                         "Rien n'a été exécuté. Appuyez sur Alt+V pour exécuter l'action principale.",
                         "Le cheat n'a pas été exécuté."),
    "texts_german.xml": ("Ausgewählt.", "Hauptaktion ausgeführt.", "Alternativaktion ausgeführt.",
                         "Keine Alternativaktion verfügbar.",
                         "Es wurde nichts ausgeführt. Drücke Alt+V, um stattdessen die Hauptaktion auszuführen.",
                         "Der Cheat wurde nicht ausgeführt."),
    "texts_italian.xml": ("Selezionato.", "Azione principale eseguita.", "Azione alternativa eseguita.",
                          "Nessuna azione alternativa disponibile.",
                          "Non è stato eseguito nulla. Premi Alt+V per eseguire l'azione principale.",
                          "Il cheat non è stato eseguito."),
    "texts_japanese.xml": ("選択中。", "通常アクションを実行しました。", "代替アクションを実行しました。",
                           "代替アクションはありません。",
                           "何も実行されていません。通常アクションは Alt+V です。",
                           "チートは実行されませんでした。"),
    "texts_korean.xml": ("선택됨.", "기본 동작을 실행했습니다.", "대체 동작을 실행했습니다.",
                         "대체 동작이 없습니다.",
                         "아무것도 실행되지 않았습니다. 기본 동작은 Alt+V입니다.",
                         "치트가 실행되지 않았습니다."),
    "texts_polish.xml": ("Wybrano.", "Wykonano akcję główną.", "Wykonano akcję alternatywną.",
                         "Brak akcji alternatywnej.",
                         "Nic nie wykonano. Naciśnij Alt+V, aby wykonać akcję główną.",
                         "Cheat nie został wykonany."),
    "texts_russian.xml": ("Выбрано.", "Основное действие выполнено.", "Альтернативное действие выполнено.",
                          "Альтернативное действие недоступно.",
                          "Ничего не выполнено. Нажмите Alt+V, чтобы выполнить основное действие.",
                          "Чит не выполнен."),
    "texts_simplified_chinese.xml": ("已选择。", "已执行主要操作。", "已执行替代操作。",
                                     "没有可用的替代操作。",
                                     "未执行任何操作。按 Alt+V 执行主要操作。",
                                     "作弊未执行。"),
    "texts_spanish.xml": ("Seleccionado.", "Acción principal ejecutada.", "Acción alternativa ejecutada.",
                          "No hay acción alternativa disponible.",
                          "No se ejecutó nada. Pulsa Alt+V para ejecutar la acción principal.",
                          "El truco no se ejecutó."),
    "texts_traditional_chinese.xml": ("已選擇。", "已執行主要操作。", "已執行替代操作。",
                                      "沒有可用的替代操作。",
                                      "未執行任何操作。按 Alt+V 執行主要操作。",
                                      "作弊未執行。"),
}'''

s2 = re.sub(r"MARKER = \{.*?\n\}", new_marker, s, count=1, flags=re.S)
assert s2 != s, "MARKER not replaced"
s = s2

# two renamed cheats, all languages
renames = {
    '"Ignore building costs"': '"Ignore building material requirements"',
    '"Baukosten ignorieren"': '"Baumaterial-Anforderungen ignorieren"',
    '"Ignorer les coûts de construction"': '"Ignorer les exigences de matériaux"',
    '"Ignora i costi di costruzione"': '"Ignora i requisiti dei materiali"',
    '"Ignorar costes de construcción"': '"Ignorar requisitos de materiales"',
    '"Ignorar custos de construção"': '"Ignorar requisitos de materiais"',
    '"Ignoruj koszty budowy"': '"Ignoruj wymagania materiałowe"',
    '"Игнорировать стоимость строительства"': '"Игнорировать требования к материалам"',
    '"建設費を無視"': '"建材要件を無視"',
    '"건설 비용 무시"': '"건축 자재 요구 무시"',
    '"忽略建造成本"': '"忽略建材要求"',
    '"Change owner"': '"Change ownership"',
    '"Besitzer ändern"': '"Eigentümer wechseln"',
    '"Changer de propriétaire"': '"Changer de propriétaire"',
    '"Cambia proprietario"': '"Cambia proprietà"',
    '"Cambiar propietario"': '"Cambiar propiedad"',
    '"Mudar proprietário"': '"Mudar propriedade"',
    '"Zmień właściciela"': '"Zmień właściciela"',
    '"Сменить владельца"': '"Сменить владельца"',
    '"所有者を変更"': '"所有権を変更"',
    '"소유자 변경"': '"소유권 변경"',
    '"更改所有者"': '"更改所有權"',
    '"變更擁有者"': '"變更所有權"',
}
for old, new in renames.items():
    s = s.replace(old, new)

open(p, "w", encoding="utf-8", newline="\n").write(s)
print("patched MARKER + names")
