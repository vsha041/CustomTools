#!/usr/bin/env bash
# ts.sh - search the text in files from Git Bash on Windows.
#
# Read-only: it lists files with "dir", searches them with grep and awk, and
# never changes, moves or downloads your files. It makes no network calls.
# It writes one small file, ~/.ts-last, holding the path and line number (not
# the text) of the last results, so that "ts.sh -o 3" can open result 3.

usage() {
  cat <<'EOF'
Usage:  ts.sh [options] TEXT [FOLDER ...]     search (default: current folder)
        ts.sh -o NUMBER                       open that result in VS Code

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
  -o, --open NUMBER      Open a result of the last search in VS Code
  -h, --help             Show this help

Use "" as TEXT to list files by name only.

Examples
  ts.sh exception /c/Dev -n '*.cs;!*.g.cs'
  ts.sh -r 'catch\s*\(\w+' 'C:\Dev\My Project' -n '*.cs'
  ts.sh -b '("invalid operation" OR exception) AND NOT debug' /c/Dev

Online-only OneDrive files are skipped, so a search never downloads them.
UTF-16 files aren't searched. Exit code: 0 = found, 1 = not found, 2 = error.
EOF
}

die() { printf 'ts: %s\n' "$*" >&2; exit 2; }

# ---------------------------------------------------------------- options

last_file=$HOME/.ts-last
names='*'
exclude='.git;.vs;bin;obj;node_modules'
match_case=0
mode=plain
same_line=0
open_number=
args=()

set_mode() {
  [[ $mode == plain || $mode == "$1" ]] || die 'use only one of -w, -r and -b'
  mode=$1
}

while (($#)); do
  case $1 in
    -n|--names|-x|--exclude|-o|--open)
      (($# >= 2)) || die "$1 needs a value"
      case $1 in
        -n|--names)   names=$2 ;;
        -x|--exclude) exclude=$2 ;;
        *)            open_number=$2 ;;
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

# ---------------------------------------------------------------- open a result

if [[ -n $open_number ]]; then
  [[ $open_number =~ ^[1-9][0-9]*$ ]] || die '-o needs a result number, such as -o 3'
  [[ -s $last_file ]] || die 'there are no results to open; run a search first'
  target=$(sed -n "${open_number}p" "$last_file")
  [[ -n $target ]] || die "the last search had only $(wc -l < "$last_file") results"
  code=$(command -v code)
  for folder in "${LOCALAPPDATA:-}/Programs" "${PROGRAMFILES:-}"; do
    [[ -z $code && -f "$folder/Microsoft VS Code/bin/code" ]] && code="$folder/Microsoft VS Code/bin/code"
  done
  [[ -n $code ]] || die "VS Code's \"code\" command wasn't found. The result is $target"
  MSYS_NO_PATHCONV=1 MSYS2_ARG_CONV_EXCL='*' "$code" --goto "$target"
  exit
fi

((${#args[@]})) || { usage >&2; exit 2; }
text=${args[0]}
folders=("${args[@]:1}")
((${#folders[@]})) || folders=(.)
((same_line)) && [[ $mode != bool ]] && die '-s only works with -b'

for tool in cmd.exe cygpath gawk grep iconv xargs; do
  command -v "$tool" >/dev/null || die "$tool wasn't found. This script needs Git Bash on Windows."
done

export LC_ALL=C.UTF-8
unset CDPATH GREP_OPTIONS GREP_COLORS
umask 077
tmp=$(mktemp -d) || die "couldn't create a temporary folder"
trap 'rm -rf -- "$tmp"' EXIT
touch "$tmp/files" "$tmp/online" "$tmp/raw" "$tmp/unreadable" "$tmp/dir-errors"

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
    if (same_line ? holds(root, in_line) : hit) shown = shown FILENAME "\0" FNR ":" $0 "\n"
  }
  ENDFILE {
    if (!binary && (same_line || holds(root, in_file))) {
      if (shown == "" && !same_line) shown = FILENAME "\0" "1:(whole file matches)\n"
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

# ---------------------------------------------------------------- list the files

# cmd's "dir" reads only folder entries, so it never opens or downloads a file.
# Attribute "o" is Offline, which OneDrive sets on online-only files.
# cmd.exe: /d = ignore AutoRun, /u = write Unicode, so that names like Māori survive.
windows_dir() {
  # shellcheck disable=SC1003
  MSYS_NO_PATHCONV=1 MSYS2_ARG_CONV_EXCL='*' \
    cmd.exe /d /u /c dir /s /b "/a:$1" </dev/null 2>>"$tmp/dir-errors" |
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
        else                     keep[++keeps] = "^" to_regex(mask) "$"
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

for folder in "${folders[@]}"; do
  case $folder in
    //*|\\\\*) die "network folders aren't supported: $folder" ;;
  esac
  [[ -d $folder ]] || die "folder not found: $folder"
  root=$(cygpath -m "$(cd -- "$folder" && pwd)")
  [[ $root == [A-Za-z]:/* ]] || die "network folders aren't supported: $folder"
  (cd -- "$folder" && windows_dir -d-o) > "$tmp/list"
  select_files "$root" < "$tmp/list" >> "$tmp/files"  || die "couldn't apply -n and -x"
  (cd -- "$folder" && windows_dir o-d) > "$tmp/list"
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

# ---------------------------------------------------------------- search

# Every search writes lines of the form:  path NUL line-number:text
# "unreadable" collects error messages; awk only warns about old ANSI files there.
each() { xargs -r -d '\n' "$@" 2>>"$tmp/unreadable"; }

if [[ -z $text ]]; then
  gawk '{ printf "%s\0001:\n", $0 }' "$tmp/files" > "$tmp/raw"
elif [[ $mode == bool ]]; then
  each gawk "$bool_program" < "$tmp/files" > "$tmp/raw"
else
  # Find the files first, drop binary ones (they contain NUL), then get the lines.
  each grep -l "${grep_args[@]}" -- < "$tmp/files" |
    each gawk 'BEGINFILE { if (ERRNO) nextfile; binary = 0 }
               /\0/      { binary = 1; nextfile }
               ENDFILE   { if (!binary) print FILENAME }' |
    each grep -nHZ "${grep_args[@]}" -- > "$tmp/raw"
fi

# ---------------------------------------------------------------- show the results

TS_LAST=$last_file \
TS_SEARCHED=$(wc -l < "$tmp/files") \
TS_ONLINE=$(wc -l < "$tmp/online") \
TS_UNREADABLE=$(sort -u "$tmp/unreadable" | grep -vc '^gawk:') \
gawk '
  function count(n, word) { return n " " word (n == 1 ? "" : "s") }
  BEGIN { last = ENVIRON["TS_LAST"]; printf "" > last }
  {
    i = index($0, "\0"); path = substr($0, 1, i - 1); rest = substr($0, i + 1)
    i = index(rest, ":"); line = substr(rest, 1, i - 1); text = substr(rest, i + 1)
    sub(/^\xEF\xBB\xBF/, "", text)
    gsub(/[[:cntrl:]]+/, " ", text); sub(/^ +/, "", text); sub(/ +$/, "", text)
    if (length(text) > 200) text = substr(text, 1, 200) "..."
    printf "%4d  %s:%s  %s\n", ++results, path, line, text
    print path ":" line > last
    files[path]
  }
  END {
    fflush()
    message = count(results + 0, "result") " in " count(length(files), "file") " (" ENVIRON["TS_SEARCHED"] " searched)."
    if (ENVIRON["TS_ONLINE"] > 0) message = message " Skipped " count(ENVIRON["TS_ONLINE"], "online-only file") "."
    if (ENVIRON["TS_UNREADABLE"] > 0) message = message " Could not read " count(ENVIRON["TS_UNREADABLE"], "file") "."
    print message > "/dev/stderr"
    exit !results
  }' < <(iconv -c -f UTF-8 -t UTF-8 "$tmp/raw")   # drops bytes that old ANSI files leave behind