# The whole simulation suite in six processes side by side: bash tools/dev/suite.sh
cd "$(dirname "$0")/../.." || exit 1
D="$USERPROFILE/Tools/dotnet/dotnet.exe"; T=sim/Hadaf.Simulation.Tests; O=captures/tmp/suite; mkdir -p "$O"
"$D" build $T -c Release -v q 2>&1 | grep -E " error " | sort -u | head -5
P=FullyQualifiedName
A="$P~.AiMatchTests"
B="$P~.AiTests"
E="$P~.TrainingTests"
G="$P~.CompetitionTests|$P~.ShootoutTests"
C="$P~.RefereeTests|$P~.DeterminismTests|$P~.PossessionTests|$P~.TackleFlowTests|$P~.StreetTests"
R="$P!~.AiMatchTests&$P!~.AiTests&$P!~.TrainingTests&$P!~.CompetitionTests&$P!~.ShootoutTests&$P!~.RefereeTests&$P!~.DeterminismTests&$P!~.PossessionTests&$P!~.TackleFlowTests&$P!~.StreetTests"
i=0; for f in "$A" "$B" "$E" "$G" "$C" "$R"; do i=$((i+1)); "$D" test $T -c Release --no-build --filter "$f" > "$O/$i.txt" 2>&1 & done; wait
for i in 1 2 3 4 5 6; do tail -1 "$O/$i.txt"; grep -E "^\s+(Échoué|Failed) " "$O/$i.txt" | head; done
