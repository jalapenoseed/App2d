// The Wild circle contains experiments. Battle and Support use Wickmere 2.20.0's spell keys.
export const groups=[
 {name:'Wild magic',ids:['toll','frost','briar','eclipse','rook','undertow']},
 {name:'Battle',ids:['fireball','ebolt','flamestrike','arcane_dart','blade_spirit','earthquake']},
 {name:'Support',ids:['heal','ward','nightsight','recall','mark','cure']}
]
export const additions=[
 ['toll','The Last Toll','Bell magic','Resonance','ffcc6b b25524 fff5c9',.72,1.19,1.73,1.20,.42,false,'A phantom bell swings over the knight. Three peals send waves of gold across the stones.'],
 ['frost','Rimecage','Frost magic','Freeze','a0f6ff 2879ff e4fcff',.56,1.03,1.37,1.03,.30,false,'A dart of rime hits the paving. A crown of ice grows around the knight and shatters on release.'],
 ['briar','Bloodbriar','Thorn magic','Snare','f54c78 6dcc59 ffb591',.52,.98,1.72,1.14,.24,false,'Barbed stems wind around the knight. Their crimson flowers burst into petals as the roots retreat.'],
 ['eclipse','Eclipse','Void magic','Collapse','ff8356 9947ff ffdc97',.71,1.28,1.32,1.18,.33,false,'A black sun gathers stone and light into a tilted orbit. It collapses into a luminous shock front.'],
 ['rook','Rookfall','Dusk magic','Flock','bcafff 7738bb ff695a',.57,1.17,1.36,1.04,.26,false,'A flight of shadow rooks breaks from the caster’s hand, circles the knight and scatters into the night.'],
 ['arcane_dart','Wisp Dart','Arcane magic','Projectile','73ffe9 1b94ff e5fff9',.35,.78,.29,.75,.12,false,'Three strands of witchlight curve together around one fast-moving wisp.'],
 ['blade_spirit','Iron Choir','Spirit magic','Summon','e4bbff 9634e5 ffffff',.90,1.15,1.43,.88,.34,true,'A ring of spectral iron sweeps around the caster. In Wickmere the arrival flash anchors to the summoned Iron Echo.'],
 ['earthquake','Groundroll','Earth magic','Shockwave','ff8442 ab4623 ffd47c',1.10,1.32,.62,1.06,.21,true,'The paving splits and rises in slabs. A second ring carries the shock beyond the caster.'],
 ['nightsight','Lamplight','Light magic','Vision','ffcd68 d84c28 fff3be',.35,.59,1.43,.93,.19,true,'Three brass lanterns drift upward. Only the activation is shown here. Night vision lasts 90 seconds in Wickmere.'],
 ['recall','Recall','Waystone magic','Travel','7efbff 4251f2 d0e4ff',.90,1.17,1.17,1.03,.42,true,'A doorway into a star field opens behind the mage. The preview plays the departure and return in place.'],
 ['mark','Mark Rune','Waystone magic','Inscribe','42c9ff 2257c9 ffdb80',.75,.99,1.18,.90,.29,true,'A ring of rune stones takes the impression of the caster’s mark and sinks beneath the paving.'],
 ['cure','Cure','Life magic','Cleanse','9dfa61 27a873 fff6aa',.35,.61,.89,.98,.18,true,'A burst of green butterflies lifts the poison away and fades into a stream of pollen.']
].map(([id,name,role,kind,palette,cast,impact,hold,tail,lead,self,description])=>({id,name,role,kind,colors:palette.split(' '),cast,impact,hold,tail,lead,self,description,arcana:true}))
export const pulses=(sp)=>[0,sp.hold*.40,sp.hold*.80]
