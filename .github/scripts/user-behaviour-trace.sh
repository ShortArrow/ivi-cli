#!/usr/bin/env bash
# Checks docs/user-behaviour.md against the tests. Fails when
# - a test name (Class.Method, the method holding an underscore) or a test
#   class name (ending in Tests or UserActions) anywhere in the document does
#   not exist,
# - a test name lacks its class or its beginning, as in "Method_name",
#   "…Method_name" or "_rest_of_a_name",
# - a test carrying a UserAction trait is not named on the line of the row
#   whose ID the trait gives,
# - two rows have the same ID, or no row was found.
# A row is a line whose first cell is an ID such as VI-query-01. Names are
# looked for in the whole document, not in one column, so that a table the
# check misreads cannot hide one.
#
# Usage: user-behaviour-trace.sh <tests-file> <user-behaviour.md>
# The tests file has one line per test: "<Class.Method><TAB><IDs>", where
# <IDs> is the comma-separated values of the test's UserAction traits, or
# empty.
set -euo pipefail

awk '
  function problem(text) { print "::error::" text; problems++ }

  function read_word(word, before) {
    if (word ~ /^[A-Z][A-Za-z0-9]*[.][A-Za-z][A-Za-z0-9]*_[A-Za-z0-9_]*$/) {
      named[row, word] = 1
      if (!(word in exists)) problem(place " names " word ", which is not a test.")
    } else if (word ~ /^[A-Z][A-Za-z0-9]*(Tests|UserActions)[.][A-Za-z0-9]+$/ && word !~ /[.](cs|md)$/) {
      if (!(word in exists)) problem(place " names " word ", which is not a test.")
    } else if (word ~ /^_[A-Za-z]/ || word ~ /^[A-Z][a-z0-9]*_[A-Za-z0-9_]*$/ && word ~ /[a-z]/ || word ~ /_/ && (before ~ /…$/ || word ~ /[.].*[.]/)) {
      problem(place " names " word ", which is not a full Class.Method name.")
    } else if (word ~ /^[A-Z][A-Za-z0-9]*(Tests|UserActions)$/ && !(word in classes)) {
      problem(place " names " word ", which is not a test class.")
    }
  }

  { sub(/\r$/, "") }

  FILENAME == ARGV[1] {
    split($0, field, "\t")
    exists[field[1]] = 1
    split(field[1], part, ".")
    classes[part[1]] = 1
    if (field[2] != "") tagged[++tags] = $0
    next
  }

  {
    row = $0
    sub(/^[ \t>|*`]+/, "", row)
    if (match(row, /^[A-Z][A-Z]-[a-z0-9-]+-[0-9]+[ \t*`]*[|]/)) {
      sub(/[ \t*`]*[|].*/, "", row)
      if (row in rows) problem(row " is the ID of two rows.")
      rows[row] = 1
      count_rows++
      place = row
    } else {
      row = ""
      place = "line " FNR
    }
    rest = $0
    while (match(rest, /[A-Za-z0-9_.]+/)) {
      word = substr(rest, RSTART, RLENGTH)
      before = substr(rest, 1, RSTART - 1)
      rest = substr(rest, RSTART + RLENGTH)
      sub(/^[.]+/, "", word)
      sub(/[.]+$/, "", word)
      read_word(word, before)
    }
  }

  END {
    if (!count_rows) problem("no row with an ID was found.")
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
