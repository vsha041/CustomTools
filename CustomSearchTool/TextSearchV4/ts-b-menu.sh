#!/usr/bin/env bash
# ts-b-menu.sh - search the text in files from Git Bash on Windows.
# Version B: shows the results in a menu inside the terminal.
#
# Read-only: it lists files with "dir", searches them with grep and awk, and
# never changes, moves or downloads your files. It makes no network calls.
# It leaves nothing behind: its temporary files are deleted when you quit.

usage() {
  cat <<'HELP'
Usage:  ts-b-menu.sh [options] TEXT [FOLDER ...]     (default: current folder)

Shows the files in a menu, with the matches of the selected file below it.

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
  ts-b-menu.sh exception /c/Dev -n '*.cs;!*.g.cs'
  ts-b-menu.sh -r 'catch\s*\(\w+' 'C:\Dev\My Project' -n '*.cs'
  ts-b-menu.sh -b '("invalid operation" OR exception) AND NOT debug' /c/Dev

Keys
  Up/Down, PageUp/PageDown, Home/End, mouse wheel    move
  Enter or Right    go from a file to its matches; on a match, Enter opens VS Code
  Esc or Left       go back to the files          q    quit
  Mouse click       on a file: show its matches;  on a match: open VS Code
  (Hold Shift while dragging to select text with the mouse.)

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
[[ -t 0 && -t 1 ]] || die 'version B needs a terminal window; use A or C instead'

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

# One line per file in $tmp/file-list: name, number of matches, folder, full
# path, number of the first match. The folder is shown relative to $common.
list_result_files() {
  # shellcheck disable=SC2016
  gawk -F '\t' -v OFS='\037' -v common_file="$tmp/common" '
    function folder_of(p) { sub(/[^\/]*$/, "", p); return p }
    !($1 in matches) {
      path[++n] = $1; first[n] = NR
      f = folder_of($1)
      if (n == 1) common = f
      while (common != "" && index(f, common) != 1) sub(/[^\/]*\/$/, "", common)
    }
    { matches[$1]++ }
    END {
      print common > common_file
      for (i = 1; i <= n; i++) {
        f = folder_of(path[i]); name = substr(path[i], length(f) + 1)
        f = substr(f, length(common) + 1); sub(/\/$/, "", f)
        print name, matches[path[i]], f, path[i], first[i]
      }
    }' "$tmp/results" > "$tmp/file-list"
  common=$(< "$tmp/common")
}

open_in_code() {   # $1 = path:line
  local code folder
  code=$(command -v code)
  for folder in "${LOCALAPPDATA:-}/Programs" "${PROGRAMFILES:-}"; do
    [[ -z $code && -f "$folder/Microsoft VS Code/bin/code" ]] && code="$folder/Microsoft VS Code/bin/code"
  done
  [[ -n $code ]] || return 1
  MSYS_NO_PATHCONV=1 MSYS2_ARG_CONV_EXCL='*' "$code" --goto "$1" </dev/null >/dev/null 2>&1
}

# ================================================================ version B: menu in the terminal

prepare_text
find_files
printf 'Searching...\n'
run_search
[[ -s $tmp/results ]] || { printf '%s\n' "$summary" >&2; exit 1; }
list_result_files

names=() counts=() dirs=() paths=() firsts=() numbers=() texts=()
while IFS=$'\037' read -r name count dir path first; do
  names+=("$name") counts+=("$count") dirs+=("$dir") paths+=("$path") firsts+=("$((first - 1))")
done < "$tmp/file-list"
mapfile -t numbers < <(cut -f 2 "$tmp/results")
mapfile -t texts < <(cut -f 3 "$tmp/results")

pane=files      # the part that the arrow keys move in: files or lines
file=0          # selected file, and the first one on the screen
file_top=0
line=0          # selected line in that file, and the first one on the screen
line_top=0
message=''
resized=1

width=0
for name in "${names[@]}"; do ((${#name} <= width)) || width=${#name}; done
((width <= 45)) || width=45
printf -v blanks '%*s' "$width" ''

# ---------------------------------------------------------------- drawing
# Uses only bash itself while you move around: starting programs is slow on Windows.

fit() {         # REPLY = $1 cut to $2 characters, not counting the match markers
  local marks=${1:0:$2}
  marks=${marks//[^$'\1\2']/}
  REPLY=${1:0:$2 + ${#marks}}
}

draw() {
  local out=$'\e[H' rule i text start end row name
  if ((resized)); then
    read -r rows cols < <(stty size)
    ((rows >= 10)) || rows=10
    ((cols >= 40)) || cols=40
    file_rows=$(((rows - 4) * 2 / 5))
    ((file_rows <= ${#names[@]})) || file_rows=${#names[@]}
    line_rows=$((rows - 4 - file_rows))
    resized=0
    out=$'\e[2J\e[H'
  fi

  ((file >= file_top)) || file_top=$file
  ((file < file_top + file_rows)) || file_top=$((file - file_rows + 1))
  ((line >= line_top)) || line_top=$line
  ((line < line_top + line_rows)) || line_top=$((line - line_rows + 1))

  fit " $summary${common:+  In $common}" "$cols"
  out+=$'\e[7m'"$REPLY"$'\e[K\e[0m\r\n'
  for ((row = 0; row < file_rows; row++)); do
    i=$((file_top + row))
    if ((i < ${#names[@]})); then
      name=${names[i]}$blanks
      printf -v text '  %s %5d  %s' "${name:0:width}" "${counts[i]}" "${dirs[i]}"
      ((i != file)) || text=">${text:1}"
      fit "$text" "$cols"
      start='' end=''
      ((i != file)) || { start=$'\e[1;36m'; [[ $pane == lines ]] || start=$'\e[7m'; end=$'\e[0m'; }
      out+=$start$REPLY$end
    fi
    out+=$'\e[K\r\n'
  done

  printf -v rule '%*s' "$cols" ''
  fit "--- ${dirs[file]:+${dirs[file]}/}${names[file]}  (${counts[file]}) ${rule// /-}" "$cols"
  out+=$'\e[36m'$REPLY$'\e[0m\e[K\r\n'
  for ((row = 0; row < line_rows; row++)); do
    i=$((line_top + row))
    if ((i < counts[file])); then
      printf -v text '%7d  ' "${numbers[firsts[file] + i]}"
      fit "$text${texts[firsts[file] + i]}" "$cols"
      start='' end=$'\e[0m'
      if [[ $pane == lines ]] && ((i == line)); then start=$'\e[7m'; fi
      REPLY=${REPLY//$'\1'/$'\e[1;33m'}
      out+=$start${REPLY//$'\2'/$'\e[22;39m'}$end
    fi
    out+=$'\e[K\r\n'
  done

  if [[ -n $message ]]; then text=" $message"
  elif [[ $pane == files ]]; then text=' Up/Down or click: choose a file   Enter: go to its matches   q: quit'
  else text=' Up/Down: choose a match   Enter or click: open in VS Code   Esc: back to files   q: quit'
  fi
  fit "$text" "$((cols - 1))"
  printf '%s\e[7m%s\e[K\e[0m' "$out" "$REPLY"
}

# ---------------------------------------------------------------- keys and mouse

read_key() {    # key = the key, "click ROW", "wheel up", "wheel down", or "" for none
  local char rest=''
  key=''
  IFS= read -rsn1 -t 0.5 char
  case $? in 0) ;; 1) exit 0 ;; *) return 0 ;; esac   # 1 = the terminal was closed, >128 = nothing pressed
  case $char in
    '')    key=enter; return ;;
    $'\t') key=tab; return ;;
    $'\e') ;;
    *)     key=$char; return ;;
  esac
  IFS= read -rsn1 -t 0.05 char || { key=esc; return; }
  [[ $char == '[' || $char == O ]] || return 0
  while IFS= read -rsn1 -t 0.05 char; do
    rest+=$char
    [[ $char == [A-Za-z~] ]] && break
  done
  case $rest in
    A) key=up ;;   B) key=down ;;   C) key=right ;;   D) key=left ;;
    H|1~|7~) key=home ;;   F|4~|8~) key=end ;;   5~) key=pageup ;;   6~) key=pagedown ;;
    '<0;'*M)  rest=${rest%M}; key="click ${rest##*;}" ;;
    '<64;'*M) key='wheel up' ;;
    '<65;'*M) key='wheel down' ;;
  esac
}

select_file() {
  ((file == $1)) || line=0 line_top=0
  file=$1
}

move() {        # $1 = how far; stays inside the list
  local to last
  if [[ $pane == files ]]; then to=$((file + $1)) last=$((${#names[@]} - 1))
  else to=$((line + $1)) last=$((counts[file] - 1)); fi
  ((to >= 0)) || to=0
  ((to <= last)) || to=$last
  if [[ $pane == files ]]; then select_file "$to"; else line=$to; fi
}

open_line() {
  local target="${paths[file]}:${numbers[firsts[file] + line]}"
  if open_in_code "$target"; then message="Opened $target in VS Code"
  else message="VS Code couldn't be started. The match is at $target"; fi
}

click() {       # $1 = screen row, counted from 1
  local row=$(($1 - 2))
  if ((row >= 0 && row < file_rows)); then
    ((file_top + row < ${#names[@]})) || return 0
    pane=files; select_file "$((file_top + row))"
  elif ((row -= file_rows + 1, row >= 0 && row < line_rows && line_top + row < counts[file])); then
    pane=lines; line=$((line_top + row)); open_line
  fi
}

# Alternate screen, no cursor, no line wrapping, mouse clicks reported as SGR.
saved_stty=$(stty -g)
leave() { printf '\e[?1006l\e[?1000l\e[?7h\e[?25h\e[?1049l'; stty "$saved_stty"; rm -rf -- "$tmp"; }
trap leave EXIT
trap 'exit 130' INT TERM HUP
trap 'resized=1' WINCH
stty -echo
printf '\e[?1049h\e[?25l\e[?7l\e[?1000h\e[?1006h'

draw
while :; do
  read_key
  if [[ -z $key ]]; then ((!resized)) || draw; continue; fi
  message=''
  if [[ $pane == files ]]; then page_rows=$file_rows; else page_rows=$line_rows; fi
  case $key in
    up|k)         move -1 ;;
    down|j)       move 1 ;;
    'wheel up')   move -3 ;;
    'wheel down') move 3 ;;
    pageup)       move "-$page_rows" ;;
    pagedown)     move "$page_rows" ;;
    home)         move -1000000000 ;;
    end)          move 1000000000 ;;
    enter)        if [[ $pane == files ]]; then pane=lines; else open_line; fi ;;
    right)        pane=lines ;;
    left|esc)     pane=files ;;
    tab)          if [[ $pane == files ]]; then pane=lines; else pane=files; fi ;;
    'click '*)    click "${key#click }" ;;
    q|Q)          exit 0 ;;
  esac
  draw
done