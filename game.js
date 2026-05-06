import * as THREE from "https://unpkg.com/three@0.164.1/build/three.module.js";

const canvas = document.getElementById("game");
const ui = {
  heroSelect: document.getElementById("heroSelect"),
  start: document.getElementById("start"),
  cards: [...document.querySelectorAll(".heroCard")],
  allyScore: document.getElementById("allyScore"),
  enemyScore: document.getElementById("enemyScore"),
  modeText: document.getElementById("modeText"),
  payloadText: document.getElementById("payloadText"),
  objectiveFill: document.getElementById("objectiveFill"),
  portrait: document.getElementById("portrait"),
  heroName: document.getElementById("heroName"),
  roleName: document.getElementById("roleName"),
  hpFill: document.getElementById("hpFill"),
  hpText: document.getElementById("hpText"),
  ammoText: document.getElementById("ammoText"),
  skill1: document.getElementById("skill1"),
  skill2: document.getElementById("skill2"),
  ultimate: document.getElementById("ultimate"),
  feed: document.getElementById("feed"),
};

const HEROES = {
  kernel: {
    name: "Kernel",
    role: "Damage",
    hp: 420,
    ammo: 30,
    speed: 9.6,
    color: 0x27e4d2,
    accent: 0xffc44d,
    weapon: "카빈",
    skill1: ["스냅 대시", 4.5],
    skill2: ["펄스 폭탄", 7],
    ult: ["오버클럭", 100],
  },
  aegis: {
    name: "Aegis",
    role: "Tank",
    hp: 760,
    ammo: 8,
    speed: 7.4,
    color: 0x78b7ff,
    accent: 0x42e8dc,
    weapon: "파쇄 산탄",
    skill1: ["전방 방벽", 8],
    skill2: ["지면 강타", 9],
    ult: ["요새화", 100],
  },
  pulse: {
    name: "Pulse",
    role: "Support",
    hp: 380,
    ammo: 24,
    speed: 9.2,
    color: 0x59ef9b,
    accent: 0x8fd3ff,
    weapon: "치유 빔",
    skill1: ["속도 증폭", 7],
    skill2: ["회복장", 10],
    ult: ["팀 과충전", 100],
  },
};

const keys = new Set();
const mouse = { x: 0, y: 0, dx: 0, dy: 0, locked: false, down: false, alt: false };
const clock = new THREE.Clock();
const raycaster = new THREE.Raycaster();
const tmp = new THREE.Vector3();
const dir = new THREE.Vector3();
const arena = { w: 58, h: 42 };
const feed = [];

let selectedHero = "kernel";
let running = false;
let mode = "capture";
let capture = 0;
let allyScore = 0;
let enemyScore = 0;
let payload = 0;
let winner = "";

const scene = new THREE.Scene();
scene.background = new THREE.Color(0x081018);
scene.fog = new THREE.Fog(0x081018, 32, 92);

const camera = new THREE.PerspectiveCamera(67, innerWidth / innerHeight, 0.1, 180);
const renderer = new THREE.WebGLRenderer({ canvas, antialias: true });
renderer.setPixelRatio(Math.min(devicePixelRatio, 2));
renderer.setSize(innerWidth, innerHeight);
renderer.shadowMap.enabled = true;

const hemi = new THREE.HemisphereLight(0xb7efff, 0x111827, 1.25);
scene.add(hemi);
const sun = new THREE.DirectionalLight(0xffffff, 1.8);
sun.position.set(-18, 28, 12);
sun.castShadow = true;
sun.shadow.mapSize.set(2048, 2048);
scene.add(sun);

const world = new THREE.Group();
const actorsGroup = new THREE.Group();
const fxGroup = new THREE.Group();
scene.add(world, actorsGroup, fxGroup);

const textureLoader = new THREE.TextureLoader();
const atlas = textureLoader.load("assets/ai-texture-atlas.png");
atlas.colorSpace = THREE.SRGBColorSpace;
atlas.anisotropy = renderer.capabilities.getMaxAnisotropy();

function atlasTile(col, row) {
  const t = atlas.clone();
  t.needsUpdate = true;
  t.wrapS = THREE.ClampToEdgeWrapping;
  t.wrapT = THREE.ClampToEdgeWrapping;
  t.repeat.set(0.25, 0.5);
  t.offset.set(col * 0.25, 0.5 - (row + 1) * 0.5);
  t.colorSpace = THREE.SRGBColorSpace;
  return t;
}

const mat = {
  floor: new THREE.MeshStandardMaterial({ map: atlasTile(0, 0), color: 0xffffff, roughness: 0.48, metalness: 0.18, emissive: 0x082d35, emissiveIntensity: 0.35 }),
  wall: new THREE.MeshStandardMaterial({ map: atlasTile(1, 0), color: 0xffffff, roughness: 0.46, metalness: 0.22, emissive: 0x111a28, emissiveIntensity: 0.25 }),
  ally: new THREE.MeshStandardMaterial({ map: atlasTile(2, 0), color: 0x7ffdf4, roughness: 0.36, metalness: 0.26, emissive: 0x063f46, emissiveIntensity: 0.42 }),
  enemy: new THREE.MeshStandardMaterial({ map: atlasTile(3, 0), color: 0xffc079, roughness: 0.4, metalness: 0.22, emissive: 0x3f1705, emissiveIntensity: 0.34 }),
  payload: new THREE.MeshStandardMaterial({ map: atlasTile(0, 1), color: 0xffffff, roughness: 0.34, metalness: 0.32, emissive: 0x123b4f, emissiveIntensity: 0.46 }),
  heal: new THREE.MeshBasicMaterial({ map: atlasTile(2, 1), color: 0x96ffc2, transparent: true, opacity: 0.86 }),
  ultimate: new THREE.MeshBasicMaterial({ map: atlasTile(3, 1), color: 0xffdf78, transparent: true, opacity: 0.86 }),
  white: new THREE.MeshBasicMaterial({ color: 0xffffff }),
};

function makeBox(x, y, z, sx, sy, sz, material = mat.wall) {
  const mesh = new THREE.Mesh(new THREE.BoxGeometry(sx, sy, sz), material);
  mesh.position.set(x, y, z);
  mesh.castShadow = true;
  mesh.receiveShadow = true;
  world.add(mesh);
  return mesh;
}

const floor = new THREE.Mesh(new THREE.BoxGeometry(arena.w, 0.4, arena.h), mat.floor);
floor.position.y = -0.25;
floor.receiveShadow = true;
world.add(floor);

const colliders = [
  makeBox(0, 2.4, -arena.h / 2, arena.w, 4.8, 1),
  makeBox(0, 2.4, arena.h / 2, arena.w, 4.8, 1),
  makeBox(-arena.w / 2, 2.4, 0, 1, 4.8, arena.h),
  makeBox(arena.w / 2, 2.4, 0, 1, 4.8, arena.h),
  makeBox(-17, 1.2, -10, 9, 2.4, 3),
  makeBox(-4, 1.7, -14, 4, 3.4, 8),
  makeBox(13, 1.2, -9, 10, 2.4, 3),
  makeBox(-15, 1.2, 10, 8, 2.4, 4),
  makeBox(5, 1.7, 12, 5, 3.4, 8),
  makeBox(18, 1.2, 8, 7, 2.4, 4),
];

for (let i = -26; i <= 26; i += 4) {
  const line = new THREE.Mesh(new THREE.BoxGeometry(0.035, 0.02, arena.h), new THREE.MeshBasicMaterial({ color: i % 8 === 0 ? 0x2b7f82 : 0x26313b }));
  line.position.set(i, 0.02, 0);
  world.add(line);
}
for (let i = -18; i <= 18; i += 4) {
  const line = new THREE.Mesh(new THREE.BoxGeometry(arena.w, 0.02, 0.035), new THREE.MeshBasicMaterial({ color: i % 8 === 0 ? 0x62533a : 0x26313b }));
  line.position.set(0, 0.025, i);
  world.add(line);
}

const objectiveRing = new THREE.Mesh(
  new THREE.TorusGeometry(5.2, 0.08, 12, 96),
  new THREE.MeshBasicMaterial({ color: 0xffffff })
);
objectiveRing.rotation.x = Math.PI / 2;
objectiveRing.position.set(-4, 0.08, 0);
world.add(objectiveRing);

const payloadPath = [new THREE.Vector3(-18, 0, 0), new THREE.Vector3(-6, 0, 7), new THREE.Vector3(8, 0, 6), new THREE.Vector3(21, 0, -4)];
const payloadCart = new THREE.Group();
payloadCart.add(new THREE.Mesh(new THREE.BoxGeometry(3.1, 1.3, 2.1), mat.payload));
payloadCart.children[0].position.y = 1;
const payloadCore = new THREE.Mesh(new THREE.SphereGeometry(0.55, 24, 16), new THREE.MeshBasicMaterial({ color: 0x42e8dc }));
payloadCore.position.y = 1.95;
payloadCart.add(payloadCore);
world.add(payloadCart);

const holoBack = new THREE.Mesh(new THREE.PlaneGeometry(24, 10), mat.ultimate.clone());
holoBack.position.set(0, 7, -20.35);
holoBack.material.side = THREE.DoubleSide;
world.add(holoBack);

const healBanner = new THREE.Mesh(new THREE.PlaneGeometry(13, 5), mat.heal.clone());
healBanner.position.set(-27.9, 4.2, 0);
healBanner.rotation.y = Math.PI / 2;
healBanner.material.side = THREE.DoubleSide;
world.add(healBanner);

const hero = makeActor("player", "ally", selectedHero, -20, 0);
const enemies = [
  makeActor("Null", "enemy", "aegis", 20, -5),
  makeActor("Crash", "enemy", "kernel", 22, 4),
  makeActor("Fork", "enemy", "pulse", 19, 8),
  makeActor("Panic", "enemy", "kernel", 17, -9),
  makeActor("Segfault", "enemy", "kernel", 23, 11),
  makeActor("Daemon-X", "enemy", "aegis", 20, -13),
];
const actors = [hero, ...enemies];

function makeActor(name, team, heroId, x, z) {
  const data = HEROES[heroId];
  const group = new THREE.Group();
  const bodyMat = team === "ally" ? mat.ally.clone() : mat.enemy.clone();
  bodyMat.color.setHex(team === "ally" ? data.color : 0xffb14f);
  const legs = new THREE.Mesh(new THREE.CylinderGeometry(0.48, 0.58, 1.15, 16), bodyMat);
  const torso = new THREE.Mesh(new THREE.CapsuleGeometry(0.58, 0.75, 8, 16), bodyMat);
  const head = new THREE.Mesh(new THREE.SphereGeometry(0.34, 20, 14), new THREE.MeshStandardMaterial({ color: 0xf3f7fb, roughness: 0.38 }));
  const weapon = new THREE.Mesh(new THREE.BoxGeometry(0.22, 0.22, 1.35), new THREE.MeshStandardMaterial({ color: 0x111820, roughness: 0.42, metalness: 0.4 }));
  legs.position.y = 0.62;
  torso.position.y = 1.62;
  head.position.y = 2.45;
  weapon.position.set(0.5, 1.65, -0.8);
  [legs, torso, head, weapon].forEach((m) => {
    m.castShadow = true;
    group.add(m);
  });
  actorsGroup.add(group);
  return {
    name,
    team,
    heroId,
    group,
    pos: new THREE.Vector3(x, 0, z),
    vel: new THREE.Vector3(),
    yaw: team === "ally" ? -Math.PI / 2 : Math.PI / 2,
    hp: team === "enemy" ? Math.round(data.hp * 0.34) : data.hp,
    maxHp: team === "enemy" ? Math.round(data.hp * 0.34) : data.hp,
    ammo: data.ammo,
    maxAmmo: data.ammo,
    fireCd: 0,
    reload: 0,
    skill1: 0,
    skill2: 0,
    ult: team === "ally" ? 65 : 0,
    ultBuff: 0,
    barrier: 0,
    healZone: 0,
    alive: true,
    respawn: 0,
    radius: heroId === "aegis" ? 0.9 : 0.72,
    aiThink: Math.random(),
    target: null,
  };
}

function switchHero(id) {
  selectedHero = id;
  const oldHpRatio = Math.max(0.25, hero.hp / hero.maxHp);
  hero.heroId = id;
  const data = HEROES[id];
  hero.maxHp = data.hp;
  hero.hp = Math.round(data.hp * oldHpRatio);
  hero.maxAmmo = data.ammo;
  hero.ammo = data.ammo;
  hero.radius = id === "aegis" ? 0.9 : 0.72;
  rebuildActorMesh(hero);
  ui.cards.forEach((card) => card.classList.toggle("active", card.dataset.hero === id));
  addFeed(`${data.name} 선택`, "ally");
  updateHeroUi();
}

function rebuildActorMesh(actor) {
  actorsGroup.remove(actor.group);
  const fresh = makeActor(actor.name, actor.team, actor.heroId, actor.pos.x, actor.pos.z);
  actor.group = fresh.group;
}

function addFeed(text, team = "ally") {
  feed.unshift({ text, team, t: 4 });
  feed.splice(5);
}

function damage(target, amount, source) {
  if (!target.alive) return;
  const reduction = target.barrier > 0 ? 0.42 : 1;
  const difficultyScale = source.team === "enemy" ? 0.18 : 1.85;
  target.hp -= amount * reduction * difficultyScale;
  burst(target.pos, reduction < 1 ? 0x78b7ff : source.team === "ally" ? 0x42e8dc : 0xffbd5b, 12);
  if (target.hp <= 0) {
    target.alive = false;
    target.respawn = target === hero ? 2.4 : 9 + Math.random() * 4;
    target.group.visible = false;
    source.ult = Math.min(100, source.ult + 18);
    if (source.team === "ally") hero.ult = Math.min(100, hero.ult + 12);
    addFeed(`${source.name === "player" ? HEROES[source.heroId].name : source.name} 처치: ${target === hero ? "Kernel" : target.name}`, source.team);
    burst(target.pos, target.team === "ally" ? 0x42e8dc : 0xff8b4a, 32);
  }
}

function heal(target, amount) {
  if (!target.alive) return;
  target.hp = Math.min(target.maxHp, target.hp + amount);
  burst(target.pos, 0x59ef9b, 4);
}

function burst(pos, color, count) {
  for (let i = 0; i < count; i++) {
    const m = new THREE.Mesh(new THREE.SphereGeometry(0.045 + Math.random() * 0.055, 8, 6), new THREE.MeshBasicMaterial({ color }));
    m.position.copy(pos).add(new THREE.Vector3(0, 1.2, 0));
    m.userData.vel = new THREE.Vector3((Math.random() - 0.5) * 8, Math.random() * 5, (Math.random() - 0.5) * 8);
    m.userData.life = 0.35 + Math.random() * 0.4;
    fxGroup.add(m);
  }
}

function lineFx(from, to, color) {
  const geo = new THREE.BufferGeometry().setFromPoints([from.clone(), to.clone()]);
  const mesh = new THREE.Line(geo, new THREE.LineBasicMaterial({ color, transparent: true, opacity: 1 }));
  mesh.userData.life = 0.08;
  fxGroup.add(mesh);
}

function shoot(actor, alt = false) {
  if (!actor.alive || actor.fireCd > 0 || actor.reload > 0) return;
  const data = HEROES[actor.heroId];
  if (actor.ammo <= 0) {
    actor.reload = actor.heroId === "aegis" ? 1.35 : 1.05;
    return;
  }
  actor.ammo--;
  const enemyDelay = actor.team === "enemy" ? 2.9 : 1;
  actor.fireCd = (actor.heroId === "aegis" ? 0.72 : actor.heroId === "pulse" ? 0.13 : actor.ultBuff > 0 ? 0.055 : 0.085) * enemyDelay;

  const forward = new THREE.Vector3(Math.sin(actor.yaw), 0, Math.cos(actor.yaw)).normalize();
  const origin = actor.pos.clone().add(new THREE.Vector3(0, 1.55, 0)).add(forward.clone().multiplyScalar(0.7));
  const targets = actors.filter((a) => a.alive && a.team !== actor.team);

  if (actor.heroId === "pulse" && alt) {
    const friend = actors.filter((a) => a.alive && a.team === actor.team && a.hp < a.maxHp).sort((a, b) => a.pos.distanceTo(actor.pos) - b.pos.distanceTo(actor.pos))[0];
    if (friend && friend.pos.distanceTo(actor.pos) < 13) {
      heal(friend, 18);
      lineFx(origin, friend.pos.clone().add(new THREE.Vector3(0, 1.4, 0)), 0x59ef9b);
      return;
    }
  }

  if (actor.heroId === "aegis") {
    for (let i = 0; i < 7; i++) {
      const spread = (Math.random() - 0.5) * (actor.team === "enemy" ? 0.85 : 0.28);
      hitscan(actor, origin, actor.yaw + spread, 13, 18, targets);
    }
  } else {
    const dmg = actor.heroId === "pulse" ? 8 : actor.ultBuff > 0 ? 17 : 12;
    const spread = actor.team === "enemy" ? 0.5 : 0.035;
    hitscan(actor, origin, actor.yaw + (Math.random() - 0.5) * spread, dmg, 34, targets);
  }
}

function hitscan(actor, origin, yaw, dmg, range, targets) {
  const shotDir = new THREE.Vector3(Math.sin(yaw), 0, Math.cos(yaw)).normalize();
  let hit = null;
  let hitD = range;
  for (const t of targets) {
    const to = t.pos.clone().sub(actor.pos);
    const along = to.dot(shotDir);
    if (along <= 0 || along > hitD) continue;
    const side = to.sub(shotDir.clone().multiplyScalar(along)).length();
    if (side < t.radius + 0.22) {
      hit = t;
      hitD = along;
    }
  }
  const end = origin.clone().add(shotDir.multiplyScalar(hitD));
  lineFx(origin, end, actor.team === "ally" ? 0x42e8dc : 0xffbd5b);
  if (hit) damage(hit, dmg, actor);
}

function useSkill(actor, slot) {
  const h = HEROES[actor.heroId];
  if (slot === 1 && actor.skill1 <= 0) {
    actor.skill1 = h.skill1[1];
    if (actor.heroId === "kernel") {
      actor.pos.add(new THREE.Vector3(Math.sin(actor.yaw), 0, Math.cos(actor.yaw)).multiplyScalar(5.2));
      addFeed("스냅 대시", actor.team);
    } else if (actor.heroId === "aegis") {
      actor.barrier = 4.5;
      addFeed("전방 방벽 전개", actor.team);
    } else {
      actor.ultBuff = 4.5;
      addFeed("속도 증폭", actor.team);
    }
  }
  if (slot === 2 && actor.skill2 <= 0) {
    actor.skill2 = h.skill2[1];
    if (actor.heroId === "kernel") {
      areaDamage(actor, actor.pos.clone().add(new THREE.Vector3(Math.sin(actor.yaw), 0, Math.cos(actor.yaw)).multiplyScalar(8)), actor.team === "enemy" ? 2.4 : 5.2, actor.team === "enemy" ? 24 : 125);
      addFeed("펄스 폭탄 폭발", actor.team);
    } else if (actor.heroId === "aegis") {
      areaDamage(actor, actor.pos.clone().add(new THREE.Vector3(Math.sin(actor.yaw), 0, Math.cos(actor.yaw)).multiplyScalar(4)), actor.team === "enemy" ? 2.8 : 5.4, actor.team === "enemy" ? 20 : 105);
      addFeed("지면 강타", actor.team);
    } else {
      actor.healZone = 5.5;
      addFeed("회복장 설치", actor.team);
    }
  }
  if (slot === 3 && actor.ult >= 100) {
    actor.ult = 0;
    if (actor.heroId === "kernel") actor.ultBuff = 8;
    if (actor.heroId === "aegis") actor.barrier = 9;
    if (actor.heroId === "pulse") actors.filter((a) => a.team === actor.team).forEach((a) => {
      heal(a, 120);
      a.ultBuff = 7;
    });
    addFeed(`${h.ult[0]} 활성화`, actor.team);
  }
}

function areaDamage(actor, center, radius, dmg) {
  burst(center, actor.team === "ally" ? 0x42e8dc : 0xffbd5b, 42);
  actors.filter((a) => a.alive && a.team !== actor.team).forEach((a) => {
    const d = a.pos.distanceTo(center);
    if (d < radius) damage(a, dmg * (1 - d / radius), actor);
  });
}

function collide(actor) {
  actor.pos.x = THREE.MathUtils.clamp(actor.pos.x, -arena.w / 2 + 1, arena.w / 2 - 1);
  actor.pos.z = THREE.MathUtils.clamp(actor.pos.z, -arena.h / 2 + 1, arena.h / 2 - 1);
  for (const c of colliders.slice(4)) {
    const p = c.position;
    const sx = c.geometry.parameters.width / 2 + actor.radius;
    const sz = c.geometry.parameters.depth / 2 + actor.radius;
    const dx = actor.pos.x - p.x;
    const dz = actor.pos.z - p.z;
    if (Math.abs(dx) < sx && Math.abs(dz) < sz) {
      if (sx - Math.abs(dx) < sz - Math.abs(dz)) actor.pos.x = p.x + Math.sign(dx || 1) * sx;
      else actor.pos.z = p.z + Math.sign(dz || 1) * sz;
    }
  }
}

function updateActor(actor, dt) {
  const data = HEROES[actor.heroId];
  actor.fireCd = Math.max(0, actor.fireCd - dt);
  actor.reload = Math.max(0, actor.reload - dt);
  actor.skill1 = Math.max(0, actor.skill1 - dt);
  actor.skill2 = Math.max(0, actor.skill2 - dt);
  actor.ultBuff = Math.max(0, actor.ultBuff - dt);
  actor.barrier = Math.max(0, actor.barrier - dt);
  actor.healZone = Math.max(0, actor.healZone - dt);
  actor.ult = Math.min(100, actor.ult + dt * 1.2);
  if (actor.reload === 0 && actor.ammo <= 0) actor.ammo = actor.maxAmmo;
  if (!actor.alive) {
    actor.respawn -= dt;
    if (actor.respawn <= 0) respawn(actor);
    return;
  }
  if (actor.healZone > 0) {
    actors.filter((a) => a.team === actor.team && a.alive && a.pos.distanceTo(actor.pos) < 5.5).forEach((a) => heal(a, dt * 18));
  }
  actor.pos.addScaledVector(actor.vel, dt);
  collide(actor);
  actor.group.position.copy(actor.pos);
  actor.group.rotation.y = actor.yaw;
  actor.group.scale.setScalar(actor.barrier > 0 ? 1.12 : 1);
  if (actor.ultBuff > 0) actor.group.children[0].material.emissive?.setHex(0x174f55);
}

function respawn(actor) {
  actor.alive = true;
  actor.hp = actor.maxHp;
  actor.ammo = actor.maxAmmo;
  actor.group.visible = true;
  const x = actor.team === "ally" ? -22 : 22;
  actor.pos.set(x, 0, -8 + Math.random() * 16);
  actor.skill1 = actor.team === "enemy" ? 5 : 0;
  actor.skill2 = actor.team === "enemy" ? 8 : 0;
  actor.ult = actor.team === "enemy" ? 0 : Math.max(actor.ult, 65);
  addFeed(`${actor.name === "player" ? HEROES[actor.heroId].name : actor.name} 재합류`, actor.team);
}

function updatePlayer(dt) {
  if (!hero.alive) return;
  const data = HEROES[hero.heroId];
  hero.yaw -= mouse.dx * 0.0025;
  mouse.dx = 0;
  const forward = new THREE.Vector3(Math.sin(hero.yaw), 0, Math.cos(hero.yaw));
  const right = new THREE.Vector3(forward.z, 0, -forward.x);
  dir.set(0, 0, 0);
  if (keys.has("KeyW")) dir.add(forward);
  if (keys.has("KeyS")) dir.sub(forward);
  if (keys.has("KeyD")) dir.add(right);
  if (keys.has("KeyA")) dir.sub(right);
  if (dir.lengthSq() > 0) dir.normalize();
  const speed = data.speed * (hero.ultBuff > 0 ? 1.35 : 1);
  hero.vel.copy(dir.multiplyScalar(speed));
  if (mouse.down) shoot(hero, mouse.alt);
}

function updateBot(bot, dt) {
  if (!bot.alive) return;
  bot.aiThink -= dt;
  const enemiesForBot = actors.filter((a) => a.alive && a.team !== bot.team);
  const nearEnemy = enemiesForBot.sort((a, b) => a.pos.distanceTo(bot.pos) - b.pos.distanceTo(bot.pos))[0];
  const objective = mode === "capture" ? new THREE.Vector3(-4, 0, 0) : payloadCart.position;
  const focus = nearEnemy && nearEnemy.pos.distanceTo(bot.pos) < 18 ? nearEnemy.pos : objective;
  tmp.copy(focus).sub(bot.pos);
  bot.yaw = Math.atan2(tmp.x, tmp.z);
  const desired = focus === objective ? 0.58 : nearEnemy.pos.distanceTo(bot.pos) < 6 ? -0.55 : 0.45;
  bot.vel.set(Math.sin(bot.yaw), 0, Math.cos(bot.yaw)).multiplyScalar(HEROES[bot.heroId].speed * desired);
  if (nearEnemy && nearEnemy.pos.distanceTo(bot.pos) < 18 && Math.random() < 0.42) shoot(bot, bot.heroId === "pulse" && Math.random() < 0.18);
  if (bot.aiThink <= 0) {
    bot.aiThink = 3.2 + Math.random() * 2.8;
    if (Math.random() < 0.16) useSkill(bot, 1);
    if (Math.random() < 0.1) useSkill(bot, 2);
    if (bot.ult >= 100 && Math.random() < 0.08) useSkill(bot, 3);
  }
}

function updateMode(dt) {
  const point = new THREE.Vector3(-4, 0, 0);
  const inside = actors.filter((a) => a.alive && a.pos.distanceTo(point) < 5.2);
  const ac = inside.filter((a) => a.team === "ally").length;
  const ec = inside.filter((a) => a.team === "enemy").length;
  if (mode === "capture") {
    capture = THREE.MathUtils.clamp(capture + (ac * 0.52 - ec * 0.035) * dt, -1, 1);
    if (capture >= 1) {
      mode = "payload";
      capture = 1;
      addFeed("A 지점 확보. 화물을 호위하세요.", "ally");
    }
    if (capture <= -1) {
      enemyScore = Math.min(100, enemyScore + dt * 0.8);
      capture = -0.85;
    }
  } else {
    const cart = payloadCart.position;
    const nearAllies = actors.filter((a) => a.alive && a.team === "ally" && a.pos.distanceTo(cart) < 5).length;
    const nearEnemies = actors.filter((a) => a.alive && a.team === "enemy" && a.pos.distanceTo(cart) < 5).length;
    payload = THREE.MathUtils.clamp(payload + (nearAllies > 0 ? dt * 0.09 : nearEnemies > 0 ? -dt * 0.004 : 0), 0, 1);
    allyScore = payload * 100;
    if (payload >= 1) winner = "UNIX6 승리";
    setPayloadPosition(payload);
  }
  if (enemyScore >= 100) winner = "NULL 승리";
}

function setPayloadPosition(t) {
  const scaled = t * (payloadPath.length - 1);
  const i = Math.min(payloadPath.length - 2, Math.floor(scaled));
  const f = scaled - i;
  payloadCart.position.lerpVectors(payloadPath[i], payloadPath[i + 1], f);
}

function updateCamera(dt) {
  const back = new THREE.Vector3(-Math.sin(hero.yaw), 0, -Math.cos(hero.yaw));
  const side = new THREE.Vector3(Math.cos(hero.yaw), 0, -Math.sin(hero.yaw)).multiplyScalar(1.8);
  const desired = hero.pos.clone().add(back.multiplyScalar(7.8)).add(side).add(new THREE.Vector3(0, 4.2, 0));
  camera.position.lerp(desired, 1 - Math.pow(0.001, dt));
  const look = hero.pos.clone().add(new THREE.Vector3(Math.sin(hero.yaw) * 5, 1.6, Math.cos(hero.yaw) * 5));
  camera.lookAt(look);
}

function updateFx(dt) {
  for (const f of [...fxGroup.children]) {
    f.userData.life -= dt;
    if (f.userData.vel) {
      f.userData.vel.y -= dt * 8;
      f.position.addScaledVector(f.userData.vel, dt);
    }
    if (f.material.opacity !== undefined) {
      f.material.transparent = true;
      f.material.opacity = Math.max(0, f.userData.life / 0.4);
    }
    if (f.userData.life <= 0) fxGroup.remove(f);
  }
  objectiveRing.material.color.setHex(capture >= 0 ? 0x42e8dc : 0xffbd5b);
  payloadCore.material.color.setHex(mode === "payload" ? 0x42e8dc : 0x56616f);
}

function updateUi() {
  feed.forEach((f) => (f.t -= 1 / 60));
  while (feed.length && feed[feed.length - 1].t <= 0) feed.pop();
  ui.feed.innerHTML = feed.map((f) => `<p style="border-color:${f.team === "ally" ? "#42e8dc" : "#ffbd5b"}66">${f.text}</p>`).join("");
  ui.allyScore.textContent = `${Math.floor(allyScore)}%`;
  ui.enemyScore.textContent = `${Math.floor(enemyScore)}%`;
  ui.modeText.textContent = winner || (mode === "capture" ? "A 지점 점령" : "화물 호위");
  ui.payloadText.textContent = mode === "capture" ? "점령 후 화물 해제" : `화물 진행 ${Math.floor(payload * 100)}%`;
  ui.objectiveFill.style.width = `${mode === "capture" ? Math.abs(capture) * 100 : payload * 100}%`;
  ui.objectiveFill.style.background = capture >= 0 ? "linear-gradient(90deg,#42e8dc,#ffe06a)" : "linear-gradient(90deg,#ffbd5b,#ff765b)";
  updateHeroUi();
}

function updateHeroUi() {
  const data = HEROES[hero.heroId];
  ui.portrait.textContent = data.name[0];
  ui.heroName.textContent = data.name;
  ui.roleName.textContent = data.role;
  ui.hpFill.style.width = `${Math.max(0, (hero.hp / hero.maxHp) * 100)}%`;
  ui.hpText.textContent = `${Math.ceil(Math.max(0, hero.hp))} / ${hero.maxHp}`;
  ui.ammoText.textContent = hero.reload > 0 ? "RELOAD" : `${hero.ammo} / ${hero.maxAmmo}`;
  abilityUi(ui.skill1, "Shift", data.skill1[0], hero.skill1, data.skill1[1]);
  abilityUi(ui.skill2, "E", data.skill2[0], hero.skill2, data.skill2[1]);
  abilityUi(ui.ultimate, "Q", data.ult[0], 100 - hero.ult, 100);
}

function abilityUi(el, key, label, cd, max) {
  el.querySelector("span").textContent = cd <= 0 ? key : cd > 12 ? `${Math.floor(100 - cd)}%` : cd.toFixed(1);
  el.querySelector("b").textContent = label;
  el.querySelector("i").style.height = `${THREE.MathUtils.clamp(cd / max, 0, 1) * 100}%`;
  el.classList.toggle("ready", cd <= 0);
}

function resetRound() {
  mode = "capture";
  capture = 0;
  allyScore = 0;
  enemyScore = 0;
  payload = 0;
  winner = "";
  feed.length = 0;
  setPayloadPosition(0);
  actors.forEach(respawn);
  hero.pos.set(-21, 0, 0);
  addFeed("싱글플레이 시작. AI 적을 돌파하고 A 지점을 확보하세요.", "ally");
}

function frame() {
  const dt = Math.min(0.033, clock.getDelta());
  if (running && !winner) {
    updatePlayer(dt);
    enemies.forEach((e) => updateBot(e, dt));
    actors.forEach((a) => updateActor(a, dt));
    updateMode(dt);
    updateCamera(dt);
  }
  updateFx(dt);
  updateUi();
  renderer.render(scene, camera);
  requestAnimationFrame(frame);
}

function start(event) {
  event?.preventDefault?.();
  event?.stopPropagation?.();
  if (running) return;
  running = true;
  ui.heroSelect.classList.add("hidden");
  ui.heroSelect.style.display = "none";
  addFeed("전장 진입. 매우 쉬움 모드로 AI 적을 제압하세요.", "ally");
  try {
    canvas.requestPointerLock?.();
  } catch {
    addFeed("마우스 잠금 없이 시작합니다.", "ally");
  }
}

addEventListener("resize", () => {
  camera.aspect = innerWidth / innerHeight;
  camera.updateProjectionMatrix();
  renderer.setSize(innerWidth, innerHeight);
});

addEventListener("keydown", (e) => {
  keys.add(e.code);
  if (!running && (e.code === "Enter" || e.code === "Space")) start(e);
  if (e.code === "Digit1") switchHero("kernel");
  if (e.code === "Digit2") switchHero("aegis");
  if (e.code === "Digit3") switchHero("pulse");
  if (e.code === "ShiftLeft") useSkill(hero, 1);
  if (e.code === "KeyE") useSkill(hero, 2);
  if (e.code === "KeyQ") useSkill(hero, 3);
  if (e.code === "KeyR") hero.reload = 1.05;
  if (e.code === "Enter" && winner) resetRound();
  if (["Space", "ShiftLeft", "KeyW", "KeyA", "KeyS", "KeyD"].includes(e.code)) e.preventDefault();
});
addEventListener("keyup", (e) => keys.delete(e.code));
addEventListener("mousedown", (e) => {
  if (e.target.closest?.("#heroSelect")) return;
  if (!running) start();
  mouse.down = e.button === 0;
  mouse.alt = e.button === 2;
});
addEventListener("mouseup", () => {
  mouse.down = false;
  mouse.alt = false;
});
addEventListener("contextmenu", (e) => e.preventDefault());
addEventListener("mousemove", (e) => {
  mouse.dx += document.pointerLockElement === canvas ? e.movementX : (e.clientX - innerWidth / 2) * 0.004;
  mouse.x = e.clientX;
  mouse.y = e.clientY;
});
document.addEventListener("pointerlockchange", () => {
  mouse.locked = document.pointerLockElement === canvas;
});
ui.heroSelect.addEventListener("pointerdown", (e) => e.stopPropagation());
ui.cards.forEach((card) => card.addEventListener("click", (e) => {
  e.preventDefault();
  e.stopPropagation();
  switchHero(card.dataset.hero);
}));
["click", "pointerup", "touchend"].forEach((type) => {
  ui.start.addEventListener(type, start);
});

setPayloadPosition(0);
switchHero("kernel");
resetRound();
updateCamera(1);
frame();
