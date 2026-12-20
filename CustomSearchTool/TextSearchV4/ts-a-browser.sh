#!/usr/bin/env bash
# ts-a-browser.sh - search the text in files from Git Bash on Windows.
# Version A: shows the results as a page in your web browser.
#
# Read-only: it lists files with "dir", searches them with grep and awk, and
# never changes, moves or downloads your files. It makes no network calls.
# It writes one file, ts-results.html in your temporary folder, which holds the
# matching lines. Each search replaces it, and you can delete it at any time.

usage() {
  cat <<'HELP'
Usage:  ts-a-browser.sh [options] TEXT [FOLDER ...]     (default: current folder)

Opens a page in your browser: click a file to see its matches, and click a match
to open that line in VS Code. The page is saved as ts-results.html in your
temporary folder, and the next search replaces it.

  -n, --names MASKS      File names, e.g. '*.cs;*.xaml;!*.g.cs'   (default: *)
                         A mask starting with ! or NOT: leaves those files out.
                         Use single quotes around !, because in double quotes
                         bash replaces it with text from your command history.
  -x, --exclude FOLDERS  Folders to skip at any level. Use "" to skip none.
                         (default: .git;.vs;bin;obj;node_modules)
  -c, --case             Match case
  -w, --word             Match TEXT as a whole word
  -r, --regex            TEXT is a regular expression (\d, \b, lookahead...)
  -b, --bool             TEXT uses AND, OR, NOT, ( ) and "quoted phrases"
  -s, --same-line        With -b: the whole expression must match on one line.
                         Without it, the words can be anywhere in the file.
  -h, --help             Show this help

Use "" as TEXT to list files by name only.

Examples
  ts-a-browser.sh exception /c/Dev -n '*.cs;!*.g.cs'
  ts-a-browser.sh -r 'catch\s*\(\w+' 'C:\Dev\My Project' -n '*.cs'
  ts-a-browser.sh -b '("invalid operation" OR exception) AND NOT debug' /c/Dev

Online-only OneDrive files are skipped, so a search never downloads them.
UTF-16 files aren't searched. Exit code: 0 = found, 1 = not found, 2 = error.
HELP
}

die() { printf 'ts: %s\n' "$*" >&2; exit 2; }

# ---------------------------------------------------------------- options

names='*'
exclude='.git;.vs;bin;obj;node_modules'
match_case=0
mode=plain
same_line=0
args=()

set_mode() {
  [[ $mode == plain || $mode == "$1" ]] || die 'use only one of -w, -r and -b'
  mode=$1
}

while (($#)); do
  case $1 in
    -n|--names|-x|--exclude)
      (($# >= 2)) || die "$1 needs a value"
      case $1 in
        -n|--names)   names=$2 ;;
        -x|--exclude) exclude=$2 ;;
      esac
      shift ;;
    -c|--case)      match_case=1 ;;
    -w|--word)      set_mode word ;;
    -r|--regex)     set_mode regex ;;
    -b|--bool)      set_mode bool ;;
    -s|--same-line) same_line=1 ;;
    -h|--help)      usage; exit 0 ;;
    --)             shift; args+=("$@"); break ;;
    -?*)            die "unknown option: $1  (put -- before text that starts with a dash)" ;;
    *)              args+=("$1") ;;
  esac
  shift
done

((${#args[@]})) || { usage >&2; exit 2; }
text=${args[0]-}
folders=("${args[@]:1}")
((${#folders[@]})) || folders=(.)
((same_line)) && [[ $mode != bool ]] && die '-s only works with -b'

for tool in cmd.exe cygpath gawk grep iconv xargs; do
  command -v "$tool" >/dev/null || die "$tool wasn't found. This script needs Git Bash on Windows."
done

export LC_ALL=C.UTF-8
unset CDPATH GREP_OPTIONS
umask 077
tmp=$(mktemp -d) || die "couldn't create a temporary folder"
trap 'rm -rf -- "$tmp"' EXIT
touch "$tmp/files" "$tmp/online" "$tmp/raw" "$tmp/unreadable" "$tmp/dir-errors"

# ================================================================ search
# This part is identical in the A, B and C scripts.

# ---------------------------------------------------------------- AND / OR / NOT

# shellcheck disable=SC2016
bool_program='
  function fail(message) { print "ts: " message > "/dev/stderr"; exit 2 }
  function token(t, v) { type[++count] = t; value[count] = v }
  function node(o, l, r) { op[++nodes] = o; left[nodes] = l; right[nodes] = r; return nodes }

  function read_tokens(s,   c, w) {
    while (s != "") {
      c = substr(s, 1, 1)
      if (c ~ /[[:space:]]/) { s = substr(s, 2); continue }
      if (c == "(" || c == ")") { token(c, c); s = substr(s, 2); continue }
      if (c == "\"") {
        w = ""; s = substr(s, 2)
        while (s != "" && substr(s, 1, 1) != "\"") {
          if (substr(s, 1, 2) == "\\\"") s = substr(s, 2)
          w = w substr(s, 1, 1); s = substr(s, 2)
        }
        if (s == "" || w == "") fail("check the quotes in the expression")
        s = substr(s, 2); token("TERM", w); continue
      }
      match(s, /^[^[:space:]()"]+/)
      w = substr(s, 1, RLENGTH); s = substr(s, RLENGTH + 1)
      if (w == "AND" || w == "OR" || w == "NOT") token(w, w); else token("TERM", w)
    }
    token("END", "")
  }

  # OR binds loosest, then AND (also implied between two words), then NOT.
  function parse_or(   n) {
    n = parse_and()
    while (type[at] == "OR") { at++; n = node("OR", n, parse_and()) }
    return n
  }
  function parse_and(   n) {
    n = parse_not()
    while (type[at] ~ /^(AND|NOT|TERM|\()$/) {
      if (type[at] == "AND") at++
      n = node("AND", n, parse_not())
    }
    return n
  }
  function parse_not(   n, t) {
    if (type[at] == "NOT") {
      at++; negated = !negated; n = parse_not(); negated = !negated
      return node("NOT", n, 0)
    }
    if (type[at] == "(") {
      at++; n = parse_or()
      if (type[at] != ")") fail("a closing parenthesis is missing")
      at++; return n
    }
    if (type[at] != "TERM") fail("expected a word or phrase in the expression")
    t = match_case ? value[at] : tolower(value[at]); at++
    terms[t]; if (!negated) wanted[t]
    return node("TERM", t, 0)
  }
  function holds(n, present) {
    if (op[n] == "TERM") return left[n] in present
    if (op[n] == "NOT")  return !holds(left[n], present)
    if (op[n] == "AND")  return holds(left[n], present) && holds(right[n], present)
    return holds(left[n], present) || holds(right[n], present)
  }
  # Marks the matches the way grep --color does, up to 50 per line.
  function mark(s,   low, out, best, size, t, i, n) {
    while (n++ < 50) {
      low = match_case ? s : tolower(s); best = 0
      for (t in wanted)
        if ((i = index(low, t)) && (!best || i < best || (i == best && length(t) > size))) { best = i; size = length(t) }
      if (!best) break
      out = out substr(s, 1, best - 1) "\033[01m" substr(s, best, size) "\033[m"
      s = substr(s, best + size)
    }
    return out s
  }

  BEGIN {
    match_case = ENVIRON["TS_CASE"]; same_line = ENVIRON["TS_SAME_LINE"]
    read_tokens(ENVIRON["TS_TEXT"]); at = 1; root = parse_or()
    if (type[at] != "END") fail("there is an unexpected closing parenthesis")
    if (ENVIRON["TS_CHECK"]) exit 0
  }
  BEGINFILE {
    if (ERRNO) { print FILENAME > "/dev/stderr"; nextfile }
    binary = 0; shown = ""; delete in_file
  }
  /\0/ { binary = 1; nextfile }
  {
    line = match_case ? $0 : tolower($0); hit = 0; delete in_line
    for (t in terms) if (index(line, t)) { in_line[t]; in_file[t]; if (t in wanted) hit = 1 }
    if (same_line ? holds(root, in_line) : hit) shown = shown FILENAME "\0" FNR ":" mark($0) "\n"
  }
  ENDFILE {
    if (!binary && (same_line || holds(root, in_file))) {
      if (shown == "" && !same_line) shown = FILENAME "\0" "1:(the whole file matches)\n"
      printf "%s", shown
    }
  }'

# ---------------------------------------------------------------- check TEXT

# Windows lines end in CR LF, and grep keeps the CR, so "foo$" would never match.
# Let an unescaped $ outside [...] also match just before the CR.
allow_cr() {
  local s=$1 out='' c in_class=0 i
  for ((i = 0; i < ${#s}; i++)); do
    c=${s:i:1}
    case $c in
      \\) c=${s:i:2}; i=$((i + 1)) ;;
      \[) in_class=1 ;;
      \]) in_class=0 ;;
      \$) ((in_class)) || c='(?=\r?$)' ;;
    esac
    out+=$c
  done
  printf '%s' "$out"
}

prepare_text() {
  [[ $text != *$'\n'* ]] || die 'TEXT must be a single line'
  grep_args=(-a)
  ((match_case)) || grep_args+=(-i)
  case $mode in
    plain) grep_args+=(-F -e "$text") ;;
    word)  grep_args+=(-F -w -e "$text") ;;
    regex) grep_args+=(-P -e "$(allow_cr "$text")")
           grep "${grep_args[@]}" </dev/null 2>"$tmp/regex"
           (($? < 2)) || die "invalid regular expression: $(sed 's/^grep: //' "$tmp/regex")" ;;
    bool)  export TS_TEXT=$text TS_CASE=$match_case TS_SAME_LINE=$same_line
           [[ -z $text ]] || TS_CHECK=1 gawk "$bool_program" </dev/null || exit 2 ;;
  esac
}

# ---------------------------------------------------------------- list the files

# cmd's "dir" reads only folder entries, so it never opens or downloads a file.
# Attribute "o" is Offline, which OneDrive sets on online-only files.
# cmd.exe: /d = ignore AutoRun, /u = write Unicode, so that names like Māori survive.
windows_dir() {
  # shellcheck disable=SC1003
  MSYS_NO_PATHCONV=1 MSYS2_ARG_CONV_EXCL='*' \
    cmd.exe /d /u /c dir "$@" </dev/null 2>>"$tmp/dir-errors" |
    iconv -c -f UTF-16LE -t UTF-8 | tr -d '\r' | tr '\\' '/'
}

# Keep the files that pass the name masks and aren't in an excluded folder.
select_files() {
  # shellcheck disable=SC2016
  TS_ROOT=$1 TS_NAMES=$names TS_EXCLUDE=$exclude gawk '
    function to_regex(mask) {
      gsub(/\\/, "/", mask); sub(/\/+$/, "", mask)
      gsub(/[].^$(){}+|[]/, "\\\\&", mask)
      gsub(/\*/, ".*", mask); gsub(/\?/, ".", mask)
      return tolower(mask)
    }
    BEGIN {
      n = split(ENVIRON["TS_NAMES"], masks, ";")
      for (i = 1; i <= n; i++) {
        mask = masks[i]; gsub(/^[[:space:]]+|[[:space:]]+$/, "", mask)
        if (mask == "") continue
        if (sub(/^(!|[Nn][Oo][Tt]:)[[:space:]]*/, "", mask)) drop[++drops] = "^" to_regex(mask) "$"
        else                                                 keep[++keeps] = "^" to_regex(mask) "$"
      }
      n = split(ENVIRON["TS_EXCLUDE"], masks, ";")
      for (i = 1; i <= n; i++) {
        mask = masks[i]; gsub(/^[[:space:]]+|[[:space:]]+$/, "", mask)
        if (mask != "") skip[++skips] = "(^|/)" to_regex(mask) "(/|$)"
      }
      root = ENVIRON["TS_ROOT"]; sub(/\/$/, "", root)
    }
    !/^[A-Za-z]:\// { next }
    {
      path = tolower($0)
      if (index(path, tolower(root) "/") == 1) path = substr(path, length(root) + 2)
      name = path; sub(/.*\//, "", name)
      folder = substr(path, 1, length(path) - length(name)); sub(/\/$/, "", folder)
      for (i = 1; i <= skips; i++) if (folder ~ skip[i]) next
      for (i = 1; i <= drops; i++) if (name ~ drop[i]) next
      ok = !keeps
      for (i = 1; i <= keeps && !ok; i++) ok = name ~ keep[i]
      if (ok) print
    }'
}

find_files() {
  local folder root
  for folder in "${folders[@]}"; do
    case $folder in
      //*|\\\\*) die "network folders aren't supported: $folder" ;;
    esac
    [[ -d $folder ]] || die "folder not found: $folder"
    root=$(cygpath -m "$(cd -- "$folder" && pwd)")
    [[ $root == [A-Za-z]:/* ]] || die "network folders aren't supported: $folder"
    (cd -- "$folder" && windows_dir /s /b /a:-d-o) > "$tmp/list"
    select_files "$root" < "$tmp/list" >> "$tmp/files"  || die "couldn't apply -n and -x"
    (cd -- "$folder" && windows_dir /s /b /a:o-d) > "$tmp/list"
    select_files "$root" < "$tmp/list" >> "$tmp/online" || die "couldn't apply -n and -x"
  done
  sort -u -o "$tmp/files" "$tmp/files"
  sort -u -o "$tmp/online" "$tmp/online"
  if [[ ! -s $tmp/files ]]; then
    printf 'ts: no files to search. Check the folder, -n and -x.\n' >&2
    [[ ! -s $tmp/online ]] || printf 'Skipped %d online-only files.\n' "$(wc -l < "$tmp/online")" >&2
    iconv -c -f UTF-16LE -t UTF-8 "$tmp/dir-errors" | tr -d '\r' | grep . | sort -u | head -3 >&2
    exit 1
  fi
}

# ---------------------------------------------------------------- search

each() { xargs -r -d '\n' "$@" 2>>"$tmp/unreadable"; }

# Searches the files listed in $tmp/files. Leaves one line per match in
# $tmp/results (path TAB line-number TAB text, with each match between the
# characters 001 and 002) and a one-line summary in $summary.
run_search() {
  # Each search writes:  path NUL line-number:text
  if [[ -z $text ]]; then
    gawk '{ printf "%s\0001:(listed by name)\n", $0 }' "$tmp/files" > "$tmp/raw"
  elif [[ $mode == bool ]]; then
    each gawk "$bool_program" < "$tmp/files" > "$tmp/raw"
  else
    # Find the files first, drop binary ones (they contain NUL), then get the lines.
    each grep -l "${grep_args[@]}" -- < "$tmp/files" |
      each gawk 'BEGINFILE { if (ERRNO) nextfile; binary = 0 }
                 /\0/      { binary = 1; nextfile }
                 ENDFILE   { if (!binary) print FILENAME }' |
      GREP_COLORS='ms=01:mc=01:sl=:cx=:fn=:ln=:bn=:se=:ne' \
        each grep -nHZ --color=always "${grep_args[@]}" -- > "$tmp/raw"
  fi

  # iconv drops the stray bytes that old ANSI files leave behind.
  # shellcheck disable=SC2016
  iconv -c -f UTF-8 -t UTF-8 "$tmp/raw" | gawk '{
    i = index($0, "\0"); path = substr($0, 1, i - 1); rest = substr($0, i + 1)
    i = index(rest, ":"); line = substr(rest, 1, i - 1); text = substr(rest, i + 1)
    sub(/^\xEF\xBB\xBF/, "", text)
    gsub(/[\001\002]/, "", text); gsub(/\033\[01m/, "\001", text); gsub(/\033\[m/, "\002", text)
    gsub(/[\003-\037\177]+/, " ", text); sub(/^ +/, "", text); sub(/ +$/, "", text)
    if (length(text) > 300) {              # keep the part around the first match
      i = index(text, "\001"); i = i > 100 ? i - 60 : 1
      text = (i > 1 ? "..." : "") substr(text, i, 300) "..."
      if (gsub(/\001/, "&", text) > gsub(/\002/, "&", text)) text = text "\002"
    }
    printf "%s\t%s\t%s\n", path, line, text
  }' > "$tmp/results"

  local searched online unreadable
  searched=$(wc -l < "$tmp/files")
  online=$(wc -l < "$tmp/online")
  unreadable=$(sort -u "$tmp/unreadable" | grep -vc '^gawk:')
  # shellcheck disable=SC2016
  summary=$(gawk -F '\t' -v searched="$searched" -v online="$online" -v unreadable="$unreadable" '
    function count(n, word) { return n " " word (n == 1 ? "" : "s") }
    { files[$1] }
    END {
      printf "%s in %s (%d searched).", count(NR, "result"), count(length(files), "file"), searched
      if (online > 0) printf " Skipped %s.", count(online, "online-only file")
      if (unreadable > 0) printf " Could not read %s.", count(unreadable, "file")
    }' "$tmp/results")
}

# ================================================================ version A: page in the browser

page_top() {
  cat <<'HTML'
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Text search</title>
<style>
  :root {
    color-scheme: light dark;
    --page: #fff; --bar: #f3f7fc; --line: #d7dfe8; --text: #1c3049; --dim: #506279;
    --accent: #1261c8; --hover: #eef4fb; --picked: #d8eaff; --picked-text: #074698;
    --mark: #ffe08a; --mark-text: #000;
  }
  @media (prefers-color-scheme: dark) {
    :root {
      --page: #15191f; --bar: #1c222a; --line: #313a46; --text: #dfe6ee; --dim: #9aa8b8;
      --accent: #7db2f5; --hover: #212934; --picked: #1f3b5e; --picked-text: #d8eaff;
      --mark: #7a5c00; --mark-text: #fff;
    }
  }
  * { box-sizing: border-box; }
  [hidden] { display: none !important; }
  body { margin: 0; height: 100vh; display: flex; flex-direction: column; background: var(--page);
         color: var(--text); font: 14px/1.45 "Segoe UI", system-ui, sans-serif; }
  header { padding: 10px 16px; background: var(--bar); border-bottom: 1px solid var(--line); }
  header b { font-size: 16px; overflow-wrap: anywhere; }
  header span { color: var(--dim); margin-left: 12px; }
  main { flex: 1; display: flex; min-height: 0; }
  #left { width: 36%; min-width: 220px; max-width: 75%; resize: horizontal; overflow: hidden;
          display: flex; flex-direction: column; border-right: 1px solid var(--line); }
  #filter { margin: 10px; padding: 6px 10px; font: inherit; color: inherit; background: var(--page);
            border: 1px solid var(--line); border-radius: 5px; }
  #files { flex: 1; overflow-y: auto; }
  #files button { display: grid; grid-template-columns: 1fr auto; gap: 0 10px; width: 100%; padding: 6px 14px;
                  border: 0; background: none; color: inherit; font: inherit; text-align: left; cursor: pointer; }
  #files button:hover { background: var(--hover); }
  #files button[aria-current] { background: var(--picked); color: var(--picked-text); }
  #files .name { font-weight: 600; overflow-wrap: anywhere; }
  #files .count { font-variant-numeric: tabular-nums; }
  #files .folder { grid-column: 1 / -1; color: var(--dim); font-size: 12px; overflow-wrap: anywhere; }
  #files button[aria-current] .folder { color: inherit; }
  #right { flex: 1; min-width: 0; display: flex; flex-direction: column; }
  #title { padding: 10px 16px; border-bottom: 1px solid var(--line); }
  #title b { font-size: 15px; }
  #title div { color: var(--dim); font-size: 12px; overflow-wrap: anywhere; user-select: all; }
  #lines { flex: 1; overflow-y: auto; padding: 6px 0; }
  #lines a { display: grid; grid-template-columns: 5.5em 1fr; gap: 14px; padding: 3px 16px; color: inherit;
             text-decoration: none; font: 13px/1.5 Consolas, "Cascadia Mono", monospace; }
  #lines a:hover { background: var(--hover); }
  #lines a:hover .number { text-decoration: underline; }
  #lines .number { color: var(--accent); text-align: right; }
  #lines .code { white-space: pre-wrap; overflow-wrap: anywhere; }
  mark { background: var(--mark); color: var(--mark-text); border-radius: 2px; }
  :focus-visible { outline: 2px solid var(--accent); outline-offset: -2px; }
  .empty { padding: 14px; color: var(--dim); }
</style>
</head>
<body>
<header><b id="query"></b><span id="summary"></span></header>
<main>
  <section id="left">
    <input id="filter" type="search" placeholder="Filter files" aria-label="Filter files" autocomplete="off">
    <nav id="files" aria-label="Files"></nav>
  </section>
  <section id="right">
    <div id="title"><b></b><div></div></div>
    <div id="lines"></div>
  </section>
</main>
<script type="application/json" id="data">
HTML
}

page_bottom() {
  cat <<'HTML'
</script>
<script>
  const data = JSON.parse(document.getElementById('data').textContent);
  const byId = id => document.getElementById(id);
  const make = (tag, className, text) => {
    const element = document.createElement(tag);
    if (className) element.className = className;
    if (text !== undefined) element.textContent = text;
    return element;
  };
  const split = path => { const at = path.lastIndexOf('/') + 1; return [path.slice(0, at), path.slice(at)]; };

  // The folder that all files share isn't repeated in the list.
  let common = split(data.files[0].path)[0];
  for (const file of data.files)
    while (common && !file.path.startsWith(common)) common = common.slice(0, common.lastIndexOf('/', common.length - 2) + 1);

  byId('query').textContent = data.text || 'Files listed by name';
  byId('summary').textContent = data.summary;
  document.title = (data.text || 'Files') + ' - text search';

  // Matches are between the characters U+0001 and U+0002.
  function showText(element, text) {
    text.split('\u0001').forEach((part, index) => {
      const end = index ? part.indexOf('\u0002') : -1;
      if (end >= 0) element.append(make('mark', '', part.slice(0, end)));
      element.append(part.slice(end + 1));
    });
  }

  let current;
  function show(file, button) {
    if (current) current.removeAttribute('aria-current');
    current = button;
    button.setAttribute('aria-current', 'true');
    button.scrollIntoView({ block: 'nearest' });
    const [folder, name] = split(file.path);
    byId('title').firstElementChild.textContent = name;
    byId('title').lastElementChild.textContent = folder + name;
    const link = 'vscode://file/' + file.path.split('/').map((part, i) => i ? encodeURIComponent(part) : part).join('/');
    byId('lines').replaceChildren(...file.lines.map(([number, text]) => {
      const row = make('a');
      row.href = link + ':' + number;
      row.title = 'Open line ' + number + ' in VS Code';
      row.append(make('span', 'number', number));
      const code = make('span', 'code');
      showText(code, text);
      row.append(code);
      return row;
    }));
    byId('lines').scrollTop = 0;
  }

  const buttons = data.files.map(file => {
    const [folder, name] = split(file.path);
    const button = make('button');
    button.type = 'button';
    button.title = file.path;
    button.append(make('span', 'name', name), make('span', 'count', file.lines.length),
                  make('span', 'folder', folder.slice(common.length) || folder));
    button.onclick = () => show(file, button);
    return button;
  });
  const none = make('div', 'empty', 'No file names match the filter.');
  none.hidden = true;
  byId('files').append(...buttons, none);

  const visible = () => buttons.filter(button => !button.hidden);
  byId('filter').oninput = event => {
    const wanted = event.target.value.toLowerCase();
    buttons.forEach((button, i) => { button.hidden = !data.files[i].path.toLowerCase().includes(wanted); });
    const left = visible();
    none.hidden = left.length > 0;
    if (left.length && !left.includes(current)) left[0].click();
  };
  byId('left').onkeydown = event => {
    const step = { ArrowDown: 1, ArrowUp: -1 }[event.key];
    if (!step) return;
    event.preventDefault();
    const list = visible(), next = list[list.indexOf(current) + step];
    if (next) { next.click(); if (document.activeElement !== byId('filter')) next.focus(); }
  };
  buttons[0].click();
  byId('filter').focus();
</script>
</body>
</html>
HTML
}

prepare_text
find_files
run_search
[[ -s $tmp/results ]] || { printf '%s\n' "$summary" >&2; exit 1; }

page=${TEMP:-/tmp}/ts-results.html
max=20000
(($(wc -l < "$tmp/results") <= max)) || summary+=" Only the first $max are shown."
{
  page_top
  # shellcheck disable=SC2016
  TS_SHOW_TEXT=$text TS_SUMMARY=$summary gawk -F '\t' -v max="$max" '
    # "<" is escaped as well, so that no file content can end the script element.
    function json(s) {
      gsub(/\\/, "&&", s); gsub(/"/, "\\\\&", s); gsub(/</, "\\u003c", s)
      gsub(/\001/, "\\u0001", s); gsub(/\002/, "\\u0002", s); gsub(/[\003-\037]/, " ", s)
      return "\"" s "\""
    }
    BEGIN { printf "{\"text\":%s,\"summary\":%s,\"files\":[", json(ENVIRON["TS_SHOW_TEXT"]), json(ENVIRON["TS_SUMMARY"]) }
    NR > max { exit }
    $1 != path { printf "%s\n{\"path\":%s,\"lines\":[", (NR > 1 ? "]}," : ""), json($1); path = $1; comma = "" }
    { printf "%s[%d,%s]", comma, $2, json($3); comma = "," }
    END { print "]}]}" }' "$tmp/results"
  page_bottom
} > "$page" || die "couldn't write $page"

printf '%s\n' "$summary"
printf 'Opening %s\n' "$(cygpath -m "$page")"
explorer.exe "$(cygpath -w "$page")"   # opens your default browser
exit 0   # explorer.exe reports an error code even when it works