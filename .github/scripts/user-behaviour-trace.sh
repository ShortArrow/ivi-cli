#!/usr/bin/env bash
# Checks docs/user-behaviour.md against the tests. Fails when
# - a row's "Pinned by" cell names a test or a test class that does not exist,
# - a word with an underscore in that cell is not a full Class.Method name,
# - a test carrying a UserAction trait is not named by the row whose ID the
#   trait gives,
# - two rows have the same ID,
# - a table cannot be read: it lacks the column "ID" or "Pinned by", a row has
#   another number of cells than its header, or a line of it does not start
#   with a pipe.
#
# A test class is recognised by the ending Tests or UserActions.
#
# Usage: user-behaviour-trace.sh <tests-file> <user-behaviour.md>
# The tests file has one line per test: "<Class.Method><TAB><IDs>", where
# <IDs> is the comma-separated values of the test's UserAction traits, or
# empty.
set -euo pipefail

awk '
  function trim(text) { gsub(/^ +| +$/, "", text); return text }
  function problem(text) { print "::error::" text; problems++ }

  function read_header(line,   cell, i) {
    columns = split(line, cell, "|")
    id = 0; pin = 0
    for (i = 2; i < columns; i++) {
      if (trim(cell[i]) == "ID") id = i
      if (trim(cell[i]) == "Pinned by") pin = i
    }
    if (id && pin) tables++
    else problem("the table at line " FNR - 1 " lacks the column ID or Pinned by.")
  }

  function read_row(line,   cell, row, rest, word) {
    gsub(/\\[|]/, " ", line)
    if (split(line, cell, "|") != columns) {
      problem("line " FNR " has another number of cells than its header.")
      return
    }
    row = trim(cell[id])
    if (row in rows) problem(row " is the ID of two rows.")
    rows[row] = 1
    rest = cell[pin]
    while (match(rest, /[A-Za-z0-9_.]+/)) {
      word = substr(rest, RSTART, RLENGTH)
      rest = substr(rest, RSTART + RLENGTH)
      sub(/^[.]+/, "", word)
      sub(/[.]+$/, "", word)
      if (word ~ /^[A-Z][A-Za-z0-9]*[.][A-Za-z][A-Za-z0-9_]*$/) {
        named[row, word] = 1
        if (!(word in exists)) problem(row " names " word ", which is not a test.")
      } else if (word ~ /_/) {
        problem(row " names " word ", which is not a full Class.Method name.")
      } else if (word ~ /^[A-Z][A-Za-z0-9]*(Tests|UserActions)$/ && !(word in classes)) {
        problem(row " names " word ", which is not a test class.")
      }
    }
  }

  { sub(/\r$/, ""); sub(/^ +/, "") }

  FILENAME == ARGV[1] {
    split($0, field, "\t")
    exists[field[1]] = 1
    split(field[1], part, ".")
    classes[part[1]] = 1
    if (field[2] != "") tagged[++tags] = $0
    next
  }

  !/^[|]/ && (body && /[|]/ || /^:?-+:? *[|]/) {
    problem("line " FNR " belongs to a table but does not start with a pipe.")
  }
  !/^[|]/ { body = 0; header = ""; next }
  !body && header != "" && /^[|][-:| ]*-[-:| ]*$/ { read_header(header); body = 1; next }
  !body { header = $0; next }
  id && pin { read_row($0) }

  END {
    if (!tables) problem("no table with the columns ID and Pinned by was found.")
    for (t = 1; t <= tags; t++) {
      split(tagged[t], field, "\t")
      count = split(field[2], ids, ",")
      for (i = 1; i <= count; i++) {
        if ((ids[i], field[1]) in named) continue
        if (ids[i] in rows)
          problem(field[1] " carries UserAction " ids[i] ", but row " ids[i] " does not name it.")
        else
          problem(field[1] " carries UserAction " ids[i] ", and no row has that ID.")
      }
    }
    if (problems) {
      print problems " problem(s) between the user behaviour table and the tests."
      exit 1
    }
  }
' "$1" "$2"
