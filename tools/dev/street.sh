# The street match's tests, in three processes side by side: bash tools/dev/street.sh
cd "$(dirname "$0")/../.." || exit 1
D="$USERPROFILE/Tools/dotnet/dotnet.exe"
"$D" build sim/Hadaf.Simulation.Tests -c Release -v q 2>&1 | grep -E " error " | sort -u | cut -c1-220
run() { "$D" test sim/Hadaf.Simulation.Tests -c Release --no-build --filter "$1" --logger "console;verbosity=detailed" 2>&1 | grep -vE "^\s*$|NUnit|Arborescence|Messages de sortie| at Hadaf" | grep -E "Réussi|Échoué|Expected|But was|thinking|pushed|apart|dives|comes back|goes off|wins|Kick |received|one-touch|wall passes|ignitions|tick|haiba|error" | sort -u | cut -c1-600; }
N=FullyQualifiedName~StreetTests
run "$N.The_matches" & run "$N.The_lit|$N.The_ball" & run "$N.A_|$N.Same|$N.Players|$N.Sitting|$N.The_receiver" & wait
