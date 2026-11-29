const NAMES = {
  21830: 'Boulder Button Spawner', 40946: 'Breakable Root Spawner', 42752: 'Button Spawner', 6584: 'Campfire Spawner',
  63174: 'Christmas Gift Box Spawner', 49642: 'CircleSpawner', 31046: 'CircleSpawner ExplosiveSpike', 38974: 'Crate Stack Spawner',
  25312: 'Gymnasium Prefab Spawner', 43300: 'Hebios Camp Spawner', 46524: 'Hebios Closed Crate Spawner', 46522: 'Hebios Open Crate Spawner',
  11982: 'PlayerInAreaLogic', 61646: 'Player Template', 30542: 'SnowballMoundSpawner', 22418: 'SnowballSpawner', 51070: 'Spawner Test',
  18426: 'Spread Spawner Dynamic', 33858: 'TEMP Hebios Camp Spawner Barren', 33880: 'TEMP Hebios Camp Spawner Valley',
  44032: 'TEMP Watch Tower Spawner', 32620: 'Timed Respawner', 3934: 'Tree Button Spawner', 50794: 'Tree Spawner Any Ash',
  570: 'Tree Spawner Any Birch', 48358: 'Tree Spawner Any Oak', 546: 'Tree Spawner Any Redwood', 15738: 'Tree Spawner Any Standard',
  58970: 'Tree Spawner Any TEMP TEST', 34710: 'Tree Spawner Any Walnut', 57286: 'Tree Spawner Small Standard',
  62144: 'Trial Spawner MD-T1', 60910: 'Trial Spawner MD-T2', 52988: 'Trial Spawner MD-T3', 32210: 'Trial Spawner MD-W1',
  50818: 'Trial Spawner MD-W2', 7744: 'Trial Spawner T-1', 40198: 'Trial Spawner T-2', 45096: 'Trial Spawner T-3',
  49994: 'Trial Spawner T-3-Myth', 33084: 'Trial Spawner W-1', 18696: 'Trial Spawner W-2', 58286: 'Trial Spawner W-2-Crys',
  42624: 'Trial Spawner W-3', 51652: 'Turabada Spawner Automatic', 27188: 'Turabada Spawner Reactive',
};

function denied(hash) {
  const n = Number(hash);
  return Object.prototype.hasOwnProperty.call(NAMES, n) ? NAMES[n] : null;
}

module.exports = { denied, NAMES };
