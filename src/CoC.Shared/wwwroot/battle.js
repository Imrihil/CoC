// A battle stands at the top of the left panel: the panel is brought back there when one begins, wherever it was.
window.showBattle = battle => battle?.closest('.sidebar')?.scrollTo({ top: 0 });
