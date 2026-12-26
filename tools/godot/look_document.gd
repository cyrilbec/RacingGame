extends RefCounted

# Texte de materials_look.json modifiable valeur par valeur : tout ce qui n'est pas modifie garde sa mise en forme d'origine
# (fichiers ecrits a la main, une entree par ligne). Usage : const Document := preload("look_document.gd") ; var d := Document.parse(texte).

class Item:
	var kind := ""            # "object", "array" ou "leaf"
	var start := -1           # place dans le texte d'origine ; -1 : ajoute
	var end := -1
	var keys: Array[String] = []
	var items: Array = []     # Item
	var value: Variant = null # feuille
	var dirty := false
	var gone := false

var _source := ""
var _at := 0
var _failed := false
var root: Item

# Document du texte, ou null s'il n'est pas du JSON.
static func parse(text: String) -> RefCounted:
	var parsed: Variant = JSON.parse_string(text)
	if typeof(parsed) != TYPE_DICTIONARY:
		return null
	var document = new()
	document._source = text
	document._skip()
	document.root = document._read()
	return null if document._failed else document

func _skip() -> void:
	while _at < _source.length() and _source[_at] in " \t\r\n":
		_at += 1

func _string() -> String:
	var from := _at
	_at += 1
	while _at < _source.length() and _source[_at] != "\"":
		_at += 2 if _source[_at] == "\\" else 1
	_at += 1
	return str(JSON.parse_string(_source.substr(from, _at - from)))

func _read() -> Item:
	var item := Item.new()
	item.start = _at
	var opening := _source[_at]
	if opening == "{" or opening == "[":
		item.kind = "object" if opening == "{" else "array"
		var closing := "}" if opening == "{" else "]"
		_at += 1
		_skip()
		while _at < _source.length() and _source[_at] != closing:
			if opening == "{":
				item.keys.append(_string())
				_skip()
				_at += 1 # deux-points
				_skip()
			item.items.append(_read())
			_skip()
			if _at < _source.length() and _source[_at] == ",":
				_at += 1
				_skip()
		_failed = _failed or _at >= _source.length()
		_at += 1
	else:
		item.kind = "leaf"
		if opening == "\"":
			item.value = _string()
		else:
			while _at < _source.length() and not _source[_at] in ",]} \t\r\n":
				_at += 1
			item.value = JSON.parse_string(_source.substr(item.start, _at - item.start))
	item.end = _at
	return item

func _child(item: Item, key: Variant) -> Item:
	if item.kind == "object":
		var index := item.keys.find(str(key))
		return item.items[index] if index >= 0 else null
	if item.kind == "array" and typeof(key) == TYPE_INT and key < item.items.size():
		return item.items[key]
	return null

func _find(path: Array) -> Item:
	var item := root
	for key in path:
		item = _child(item, key)
		if item == null:
			return null
	return item

static func _plain(item: Item) -> Variant:
	if item.kind == "leaf":
		return item.value
	if item.kind == "array":
		return item.items.map(_plain)
	var result := {}
	for i in item.keys.size():
		result[item.keys[i]] = _plain(item.items[i])
	return result

func has(path: Array) -> bool:
	return _find(path) != null

func read(path: Array, fallback: Variant = null) -> Variant:
	var item := _find(path)
	return fallback if item == null else _plain(item)

static func _make(value: Variant) -> Item:
	var item := Item.new()
	item.dirty = true
	if value is Dictionary:
		item.kind = "object"
		for key in value:
			item.keys.append(str(key))
			item.items.append(_make(value[key]))
	elif value is Array:
		item.kind = "array"
		for entry in value:
			item.items.append(_make(entry))
	else:
		item.kind = "leaf"
		item.value = value
	return item

# Pose une valeur ; les objets manquants du chemin sont crees. Valeur inchangee : le texte d'origine reste.
func write(path: Array, value: Variant) -> void:
	var item := root
	var parents: Array[Item] = [root]
	for i in path.size():
		var next := _child(item, path[i])
		if next == null:
			if item.kind != "object":
				push_error("Chemin absent : %s" % [path])
				return
			next = _make(value if i == path.size() - 1 else {})
			item.keys.append(str(path[i]))
			item.items.append(next)
		parents.append(next)
		item = next
	if item.start >= 0 and _plain(item) == value:
		return
	var made := _make(value)
	if item.kind == made.kind and item.kind == "array" and item.items.size() == made.items.size():
		for i in item.items.size():
			if _plain(item.items[i]) != _plain(made.items[i]):
				made.items[i].start = item.items[i].start
				made.items[i].end = item.items[i].end
				item.items[i] = made.items[i]
	else:
		item.kind = made.kind
		item.keys = made.keys
		item.items = made.items
		item.value = made.value
		if made.kind != "leaf":
			item.start = -1
	for parent in parents:
		parent.dirty = true

# Ajoute une entree a la liste `path` (creee au besoin) ; rend son indice.
func append(path: Array, value: Dictionary) -> int:
	if not has(path):
		write(path, [])
	var list := _find(path)
	list.items.append(_make(value))
	var item := root
	item.dirty = true
	for key in path:
		item = _child(item, key)
		item.dirty = true
	return list.items.size() - 1

# Ajoute une entree en tete de la liste `path` (la premiere regle qui correspond l'emporte pour les familles).
func prepend(path: Array, value: Dictionary) -> void:
	if not has(path) or (read(path) as Array).is_empty():
		write(path, [value])
		return
	_reset(text())
	var list := _find(path)
	var from := list.start + 1
	var lead := _source.substr(from, (list.items[0] as Item).start - from)
	_reset(_source.insert(from, lead + _print(_make(value)) + ","))

# Retire une cle ou une entree de liste, avec sa virgule.
func remove(path: Array) -> void:
	if path.is_empty() or not has(path):
		return
	_reset(text())
	var item := root
	item.dirty = true
	for key in path:
		item = _child(item, key)
		item.dirty = true
	item.gone = true
	_reset(text())

func _reset(new_text: String) -> void:
	_source = new_text
	_at = 0
	_skip()
	root = _read()

static func number(value: float) -> String:
	var rounded := snappedf(value, 0.0001)
	if is_equal_approx(rounded, roundf(rounded)):
		return "%d.0" % int(roundf(rounded))
	return ("%.4f" % rounded).rstrip("0")

static func _leaf(value: Variant) -> String:
	return number(value) if typeof(value) == TYPE_FLOAT else JSON.stringify(value)

func text() -> String:
	return _source.substr(0, root.start) + _print(root) + _source.substr(root.end)

func _print(item: Item) -> String:
	if item.start >= 0 and not item.dirty:
		return _source.substr(item.start, item.end - item.start)
	if item.kind == "leaf":
		return _leaf(item.value)
	var opening := "{" if item.kind == "object" else "["
	var closing := "}" if item.kind == "object" else "]"
	if item.start < 0:
		var parts := PackedStringArray()
		for i in item.items.size():
			parts.append((JSON.stringify(item.keys[i]) + ": " if item.kind == "object" else "") + _print(item.items[i]))
		return opening + ", ".join(parts) + closing
	# Conteneur d'origine : son texte, chaque enfant remplace a sa place, les ajouts apres le dernier.
	var result := ""
	var cursor := item.start
	var separator := ", "
	var first := true
	var lead := "" # debut garde quand le premier enfant est retire
	for i in item.items.size():
		var child: Item = item.items[i]
		if child.start >= 0:
			var between := _source.substr(cursor, child.start - cursor)
			var inside := between.substr(1)
			var blank := inside.left(inside.length() - inside.strip_edges(true, false).length())
			if first and lead == "" and between.contains("\n"):
				separator = "," + blank
			if child.gone:
				if first and lead == "":
					lead = between.left(1) + blank
			else:
				result += lead + inside.strip_edges(true, false) if lead != "" else between
				result += _print(child)
				lead = ""
				first = false
			cursor = child.end
		else:
			if first:
				result += opening if lead == "" else lead
				if lead == "":
					cursor = item.start + 1
				lead = ""
			result += ("" if first else separator) + (JSON.stringify(item.keys[i]) + ": " if item.kind == "object" else "") + _print(child)
			first = false
	if lead != "":
		result += opening
	return result + _source.substr(cursor, item.end - cursor)
