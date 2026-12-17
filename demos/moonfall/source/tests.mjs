import assert from 'node:assert/strict'
import { test } from 'node:test'
import { readFileSync } from 'node:fs'
import { createCanvas, loadImage } from '@napi-rs/canvas'
import { Arena, book, CD, notes, Y } from './arena.mjs'
import { field } from './field.mjs'
import { meta } from './meta.mjs'

const json = name => JSON.parse(readFileSync(name, 'utf8'))
const slot = id => book.find(spell => spell.id === id).i

function run(arena, seconds, fps = 60, act = () => {}) {
  for (let i = 0; i < Math.ceil(seconds * fps) && !arena.over; i++) {
    act(arena)
    arena.tick(1 / fps)
    for (const obj of [arena.player, ...arena.mobs, ...arena.bolts]) {
      assert(Number.isFinite(obj.x + obj.y), 'Non-finite entity position')
    }
  }
}

test('Every spell has a unique input, icon, cooldown and explanation', async () => {
  const icons = json('arenaIcons.json')
  assert.equal(book.length, 15)
  assert.equal(new Set(book.map(s => s.key)).size, book.length)
  assert.equal(new Set(book.map(s => s.id)).size, book.length)
  assert.equal(icons.length, book.length)
  for (const spell of book) {
    const icon = await loadImage(icons[spell.i])
    assert(icon.width > 0 && icon.height > 0)
    assert(notes[spell.i] && CD[spell.i] > 0)
  }
})

for (const fps of [30, 60, 120]) {
  test('All 15 casts resolve and release their targets at ' + fps + ' Hz', () => {
    for (const spell of book) {
      const game = new Arena()
      game.player.hp = 50
      if (spell.id === 'ward') game.target().x = game.player.x + 67
      assert(game.cast(spell.i), spell.name)
      assert(game.cool[spell.i] > 0, spell.name)
      run(game, spell.dur + 0.05, fps)
      if (spell.id === 'heal') assert.equal(game.player.hp, 70)
      else assert(game.dmg > 0, spell.name)
      assert.equal(game.fx.length, 0, spell.name)
      assert(game.alive.every(mob => !mob.control), spell.name)
    }
  })
}

test('Bellfall shatters Winterglass and deals the 20 point bonus', () => {
  const game = new Arena({ practice: true })
  game.cast(slot('frost'))
  game.cast(slot('toll'))
  run(game, 1.65)
  assert(game.msgs.some(m => m.label === 'SHATTER'))
  assert.equal(game.dmg, 12 + 15 + 20)
})

test('Gilt Reversal redirects a bolt to its owner', () => {
  const game = new Arena({ practice: true })
  const archer = game.mobs.find(m => m.type === 'centaur')
  game.bolts.push({
    owner: archer, x: game.player.x + 290, y: game.player.y - 72,
    vx: -350, vy: 0, time: 0, damage: 13
  })
  game.cast(slot('ward'))
  run(game, 0.75)
  assert(game.bolts.some(b => b.friendly && b.target === archer))
  run(game, 1)
  assert.equal(archer.hp, archer.max - 36)
})

test('Overlapping the twelve new spells leaves no stranded enemies', () => {
  for (const a of book.slice(0, 12)) {
    for (const b of book.slice(0, 12)) {
      const game = new Arena({ practice: true })
      assert(game.cast(a.i))
      if (a === b) {
        // Repeating a spell must respect its cooldown.
        assert.equal(game.cast(b.i), false)
        run(game, game.cool[b.i] + 0.05)
        assert(game.cast(b.i))
      } else {
        game.cast(b.i)
        assert.equal(game.buffer, b.i)
      }
      run(game, 8)
      assert.equal(game.player.hp, 100)
      for (const mob of game.alive) {
        assert(!mob.control && Math.abs(mob.rot) < 0.001 && mob.y === Y,
          a.name + ' followed by ' + b.name)
      }
    }
  }
})

test('The five-wave trial can be won or lost', () => {
  const idle = new Arena()
  idle.start()
  run(idle, 60)
  assert.equal(idle.phase, 'lost')
  const trial = new Arena()
  trial.start()
  run(trial, 120, 60, game => {
    if (game.wind || game.phase !== 'battle' || !game.alive.length) return
    for (const s of book) if (game.cast(s.i, false)) break
  })
  assert.equal(trial.wave, 4)
  assert.equal(trial.phase, 'won')
  assert.equal(trial.kills, 15)
})

test('Load all sheets and draw every cast in the arena', async () => {
  const motion = json('motion/meta.json')
  const art = {}
  async function load(dir, key) {
    art[key] = await loadImage(dir + '/' + key + '.webp')
  }
  for (const key of ['night', 'dusk', ...Object.keys(meta)]) await load('art', key)
  for (const key of Object.keys(motion)) await load('motion', key)
  for (const key of ['toll', 'briar', 'rook', 'frost', 'undertow', 'nightsight']) {
    await load('fxplates', 'fx-' + key)
  }
  const draw = field(createCanvas, art, motion)
  const ctx = createCanvas(1280, 560).getContext('2d')
  for (const spell of book) {
    const game = new Arena()
    game.cast(spell.i)
    run(game, spell.impact + 0.12)
    ctx.clearRect(0, 0, 1280, 560)
    draw(ctx, game)
    assert.equal(ctx.getImageData(640, 280, 1, 1).data[3], 255, spell.name)
  }
})
