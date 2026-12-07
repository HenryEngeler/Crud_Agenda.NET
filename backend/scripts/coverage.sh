#!/usr/bin/env bash
# Roda todos os testes do backend com cobertura e gera o relatório em backend/coverage/report.
# Falha se algum teste falhar ou se Domain/Application ficarem abaixo da meta (COVERAGE_MIN, padrão 80).
# Requer Docker (testes de integração usam Testcontainers).
set -euo pipefail

cd "$(dirname "$0")/.."
MIN="${COVERAGE_MIN:-80}"

dotnet tool restore > /dev/null
rm -rf coverage

dotnet test Agenda.slnx \
  --settings coverage.runsettings \
  --collect "XPlat Code Coverage" \
  --results-directory coverage/raw

dotnet reportgenerator \
  -reports:"coverage/raw/**/coverage.cobertura.xml" \
  -targetdir:coverage/report \
  -reporttypes:"Html;TextSummary" \
  -assemblyfilters:"+Agenda.*" > /dev/null

SUMMARY=coverage/report/Summary.txt
sed -n '/^Summary/,/^$/p' "$SUMMARY"
grep -E '^Agenda\.' "$SUMMARY"
echo
echo "Relatório HTML: $(pwd)/coverage/report/index.html"

status=0
for assembly in Agenda.Domain Agenda.Application; do
  pct=$(awk -v a="$assembly" '$1 == a { gsub("%", "", $2); print $2 }' "$SUMMARY")
  if [[ -z "$pct" ]] || awk -v p="$pct" -v m="$MIN" 'BEGIN { exit !(p < m) }'; then
    echo "Cobertura de $assembly abaixo de ${MIN}% (${pct:-n/d}%)" >&2
    status=1
  else
    echo "Cobertura de $assembly: ${pct}% (meta ${MIN}%)"
  fi
done
exit $status
