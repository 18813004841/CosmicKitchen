// From the game root run node Tools/OneStroke/counter-art.cjs, then capture Library/CounterAtlas.html
// on a transparent 1792 x 896 viewport at 1x as Assets/Art/Resources/CounterAtlas.png.
const fs=require('fs');
const svg=(x,y,w,h,content)=>{let defs=Object.entries({chrome:'6a7b8e ffffff b6c8d1 647988 ffffee 8896a6',jade:'073845 039b99 35edd3 079993 024352',mint:'eafff4 56f7d7 00baa8 007c82',orange:'fff583 ffb31f ff6900',red:'ff8850 f53621 b0150a',gold:'ffff97 ffc408 f18d00',deep:'021c30 064666 159a9d',glass:'fff e1ffff 8ed0d5',spud:'fff192 ffd057 ed8a22 a64a16'}).map(([id,v])=>{let c=v.split(' '),tag=id==='spud'?'radialGradient':'linearGradient',p=id==='spud'?'cx="30%" cy="25%" r="86%"':id==='chrome'||id==='jade'?'':'x2="0" y2="1"';return '<'+tag+' id="'+id+'" '+p+'>'+c.map((col,i)=>'<stop offset="'+i/(c.length-1)+'" stop-color="#'+col+'"/>').join('')+'</'+tag+'>'}).join('');return '<svg style="left:'+x+'px;top:'+y+'px;overflow:visible" width="'+w+'" height="'+h+'" xmlns="http://www.w3.org/2000/svg" stroke-linejoin="round"><defs>'+defs+'</defs>'+content+'</svg>'};
const machine=`<defs>
<linearGradient id="body7">
<stop stop-color="#044650"/>
<stop offset=".09" stop-color="#029c98"/>
<stop offset=".16" stop-color="#61fce4"/>
<stop offset=".25" stop-color="#05b9aa"/>
<stop offset=".76" stop-color="#039a99"/>
<stop offset=".93" stop-color="#057278"/>
<stop offset="1" stop-color="#072d42"/>
</linearGradient>
<linearGradient id="ju7" x2=".15" y2="1">
<stop stop-color="#fff38b"/>
<stop offset=".45" stop-color="#ffa514"/>
<stop offset="1" stop-color="#ef5503"/>
</linearGradient>
<radialGradient id="well7" cy="1" r="1">
<stop stop-color="#2cc6cc"/>
<stop offset=".6" stop-color="#0b495e"/>
<stop offset="1" stop-color="#061a30"/>
</radialGradient>
</defs>
<ellipse cx="79" cy="155" rx="74" ry="9" fill="#002431" opacity=".65"/>
<path d="M12 41Q11 24 28 21H126Q142 22 143 38L146 135Q146 150 131 152H23Q10 151 10 137Z" stroke="#062639" stroke-width="3" fill="url(#body7)"/>
<rect x="27" y="49" width="102" height="91" rx="13" fill="url(#well7)" stroke="#00445a" stroke-width="5"/>
<path d="M25 125V72Q25 60 38 60H116Q130 60 131 73V125" fill="none" stroke="#99fff4" stroke-width="2"/>
<path d="M5 136L18 117Q21 112 32 112H124Q135 112 139 119L151 138V149Q151 158 136 159H20Q5 159 5 149Z" fill="url(#chrome)" stroke="#122938" stroke-width="3"/>
<path d="M7 137L20 119Q22 115 31 115H124Q132 115 136 120L149 138Q150 145 137 145H18Q3 145 7 137Z" fill="#d6e2e4" stroke="#fffbe5" stroke-width="2"/>
<path d="M15 137L26 120H129L141 137Q141 140 132 140H22Q12 140 15 137" fill="#3d515b"/>
<path d="M29 121L20 137" stroke="#aebfc4" stroke-width="3" stroke-linecap="round"/>
<path d="M36.5 121L28.9 137" stroke="#aebfc4" stroke-width="3" stroke-linecap="round"/>
<path d="M44 121L37.8 137" stroke="#aebfc4" stroke-width="3" stroke-linecap="round"/>
<path d="M51.5 121L46.7 137" stroke="#aebfc4" stroke-width="3" stroke-linecap="round"/>
<path d="M59 121L55.6 137" stroke="#aebfc4" stroke-width="3" stroke-linecap="round"/>
<path d="M66.5 121L64.5 137" stroke="#aebfc4" stroke-width="3" stroke-linecap="round"/>
<path d="M74 121L73.4 137" stroke="#aebfc4" stroke-width="3" stroke-linecap="round"/>
<path d="M81.5 121L82.30000000000001 137" stroke="#aebfc4" stroke-width="3" stroke-linecap="round"/>
<path d="M89 121L91.2 137" stroke="#aebfc4" stroke-width="3" stroke-linecap="round"/>
<path d="M96.5 121L100.10000000000001 137" stroke="#aebfc4" stroke-width="3" stroke-linecap="round"/>
<path d="M104 121L109 137" stroke="#aebfc4" stroke-width="3" stroke-linecap="round"/>
<path d="M111.5 121L117.9 137" stroke="#aebfc4" stroke-width="3" stroke-linecap="round"/>
<path d="M119 121L126.80000000000001 137" stroke="#aebfc4" stroke-width="3" stroke-linecap="round"/>
<path d="M126.5 121L135.7 137" stroke="#aebfc4" stroke-width="3" stroke-linecap="round"/>
<rect x="20" y="148" width="116" height="4" rx="2" fill="#3c575f"/>
<path d="M7 28L20 9Q24 2 38 2H116Q129 2 135 9L149 28V49Q149 61 136 62H20Q6 62 6 50Z" fill="url(#body7)" stroke="#043041" stroke-width="3"/>
<path d="M9 27L23 9Q27 5 39 5H115Q127 5 132 10L145 27Z" fill="url(#mint)"/>
<path d="M20 21L28 11Q30 8 41 8H114Q122 8 126 11L135 21Z" fill="#006776"/>
<path d="M33 11H120" stroke="#50d8c3" stroke-width="2"/>
<path d="M30 15H123" stroke="#50d8c3" stroke-width="2"/>
<path d="M27 19H126" stroke="#50d8c3" stroke-width="2"/>
<rect x="7" y="24" width="141" height="35" rx="12" fill="url(#body7)" stroke="#9bfff1" stroke-width="2"/>
<rect x="16" y="29" width="123" height="25" rx="10" fill="#65330e" stroke="#00303b" stroke-width="2"/>
<rect x="19" y="31" width="117" height="20" rx="8" fill="url(#ju7)"/>
<path d="M23 38Q24 34 30 34H126" stroke="#fff8cb" stroke-width="3" fill="none"/>
<circle cx="30" cy="42" r="1.7" fill="#fff4a5"/>
<circle cx="42" cy="46" r="2.7" fill="#fff4a5"/>
<circle cx="51" cy="42" r="1.7" fill="#fff4a5"/>
<circle cx="106" cy="46" r="2.7" fill="#fff4a5"/>
<circle cx="115" cy="42" r="1.7" fill="#fff4a5"/>
<circle cx="126" cy="46" r="2.7" fill="#fff4a5"/>
<path d="M58 55H98L91 72H65Z" fill="url(#chrome)" stroke="#182633" stroke-width="2"/>
<rect x="67" y="63" width="22" height="14" rx="4" fill="url(#chrome)" stroke="#112933" stroke-width="2"/>
<ellipse cx="78" cy="76" rx="10" ry="3" fill="#12252a"/>
<rect x="54" y="55" width="48" height="10" rx="5" fill="url(#chrome)" stroke="#122536" stroke-width="2"/>
<g transform="translate(78 39)">
<circle r="21" fill="#ffaa09" stroke="#79400f" stroke-width="2.5"/>
<circle r="17" fill="url(#ju7)" stroke="#fffabe" stroke-width="3"/>
<path d="M0 0V-16" stroke="#fff9ca" stroke-width="2.2" transform="rotate(0)"/>
<path d="M0 0V-16" stroke="#fff9ca" stroke-width="2.2" transform="rotate(45)"/>
<path d="M0 0V-16" stroke="#fff9ca" stroke-width="2.2" transform="rotate(90)"/>
<path d="M0 0V-16" stroke="#fff9ca" stroke-width="2.2" transform="rotate(135)"/>
<path d="M0 0V-16" stroke="#fff9ca" stroke-width="2.2" transform="rotate(180)"/>
<path d="M0 0V-16" stroke="#fff9ca" stroke-width="2.2" transform="rotate(225)"/>
<path d="M0 0V-16" stroke="#fff9ca" stroke-width="2.2" transform="rotate(270)"/>
<path d="M0 0V-16" stroke="#fff9ca" stroke-width="2.2" transform="rotate(315)"/>
<path d="M2 -19Q13 -32 30 -28Q21 -11 2 -19Z" fill="#80e32c" stroke="#126032" stroke-width="2"/>
<path d="M6 -19L23 -26" stroke="#e7ff82" stroke-width="2"/>
</g>
<ellipse cx="78" cy="131" rx="33" ry="9" fill="#041525" opacity=".76"/>
<path d="M47 88L54 127C55 139 101 139 102 127L109 88Z" fill="#acf7ff" fill-opacity=".53" stroke="#c3fffa" stroke-width="2.5"/>
<ellipse cx="78" cy="88" rx="31" ry="9" fill="#5198ab" stroke="#f5ffff" stroke-width="3"/>
<path d="M51 101L56 126Q78 137 100 126L105 101Z" fill="url(#ju7)"/>
<ellipse cx="78" cy="101" rx="27" ry="7" fill="#ffda48" stroke="#fff7b7" stroke-width="1.5"/>
<path d="M78 76V101" stroke="#ff9400" stroke-width="9"/>
<path d="M76 76V100" stroke="#ffea6e" stroke-width="3"/>
<ellipse cx="78" cy="101" rx="9" ry="2" fill="#fff7a4"/>
<g fill="#ffffee" fill-opacity=".67" stroke="white" stroke-width="1.4">
<rect x="56" y="95" width="12" height="11" rx="3" transform="rotate(-17 62 100)"/>
<rect x="86" y="94" width="13" height="12" rx="3" transform="rotate(17 92 100)"/>
</g>
<path d="M53 94L58 120" stroke="#fff" stroke-width="3" stroke-linecap="round"/>
<circle cx="78" cy="117" r="10" fill="#ff7400" stroke="#fff" stroke-width="2"/>
<path d="M78 108V126M69 117H87M72 111L84 123M84 111L72 123" stroke="#fff4d6" stroke-width="1.6"/>
<circle cx="118" cy="74" r="6" fill="#90f02c" stroke="#032835" stroke-width="2"/>
<circle cx="117" cy="72" r="2" fill="#fff"/>`;
const tray=`<path d="M5 84L22 43H180L198 84L192 131Q191 139 176 139H24Q10 139 9 129Z" fill="url(#chrome)" stroke="#242f38" stroke-width="4"/>
<path d="M8 91L24 49H178L194 91L187 114H15Z" fill="#394352" stroke="#fff9ea" stroke-width="4"/>
<defs>
<g id="portion">
<rect x="5" y="9" width="8" height="39" rx="2" fill="url(#gold)" stroke="#b55a07" stroke-width="1.5" transform="rotate(-26 9 31)"/>
<rect x="33" y="4" width="8" height="39" rx="2" fill="url(#gold)" stroke="#b55a07" stroke-width="1.5" transform="rotate(19 37 31)"/>
<rect x="15" y="0" width="8" height="39" rx="2" fill="url(#gold)" stroke="#b55a07" stroke-width="1.5" transform="rotate(-9 19 31)"/>
<rect x="26" y="6" width="8" height="39" rx="2" fill="url(#gold)" stroke="#b55a07" stroke-width="1.5" transform="rotate(7 30 31)"/>
<rect x="41" y="12" width="8" height="39" rx="2" fill="url(#gold)" stroke="#b55a07" stroke-width="1.5" transform="rotate(28 45 31)"/>
<rect x="9" y="11" width="8" height="39" rx="2" fill="url(#gold)" stroke="#b55a07" stroke-width="1.5" transform="rotate(-19 13 31)"/>
<rect x="22" y="3" width="8" height="39" rx="2" fill="url(#gold)" stroke="#b55a07" stroke-width="1.5" transform="rotate(0 26 31)"/>
<path d="M1 26Q25 35 53 26L48 60Q27 65 6 60Z" fill="url(#red)" stroke="#782516" stroke-width="2"/>
<path d="M4 28Q25 36 50 28" fill="none" stroke="#fff2a7" stroke-width="2"/>
<path d="M27 34L31 41L40 43L33 49L34 57L27 53L19 57L20 49L14 43L23 41Z" fill="url(#gold)" stroke="#fff7bc"/>
</g>
</defs>
<use href="#portion" x="43" y="1"/>
<use href="#portion" x="106" y="1"/>
<use href="#portion" x="14" y="45"/>
<use href="#portion" x="74" y="45"/>
<use href="#portion" x="134" y="45"/>
<rect x="6" y="109" width="189" height="10" rx="5" fill="url(#chrome)" stroke="#fbffff" stroke-width="2"/>
<rect x="50" y="111" width="102" height="35" rx="13" fill="#006e69" stroke="#bbfff3" stroke-width="3"/>
<text x="101" y="138" text-anchor="middle" font-family="Arial" font-weight="bold" font-size="29" fill="white">5/5</text>`;
const potato=`<svg style="left:766px;top:20px;overflow:visible" width="94" height="135" xmlns="http://www.w3.org/2000/svg">
<defs>
<radialGradient id="earth" cx="32%" cy="27%" r="79%">
<stop stop-color="#ffdc91"/>
<stop offset=".39" stop-color="#f3bc64"/>
<stop offset=".78" stop-color="#d7913d"/>
<stop offset="1" stop-color="#aa5c25"/>
</radialGradient>
<path id="tater" d="M17 31Q22 13 39 8C46 5 51 8 57 8C70 8 78 20 80 33C82 44 78 48 83 61C88 74 86 87 80 102C77 110 72 113 64 119Q56 127 41 125C34 125 30 121 24 119Q13 113 10 100C6 88 7 79 11 67C15 56 10 45 17 31Z"/>
<clipPath id="tclip">
<use href="#tater"/>
</clipPath>
</defs>
<ellipse cx="46" cy="122" rx="39" ry="8" fill="#002d28" opacity=".5"/>
<g transform="rotate(9 47 69)">
<use href="#tater" fill="url(#earth)" stroke="#703e19" stroke-width="2.7"/>
<g clip-path="url(#tclip)">
<path d="M11 85Q29 57 22 39Q31 10 66 12Q43 -3 11 21Z" fill="#ffedaf" opacity=".43"/>
<path d="M18 112Q54 131 78 79L81 38L96 107L54 135Z" fill="#8b491b" opacity=".19"/>
<circle cx="0" cy="116" r="0.5" fill="#8a451b" opacity="0.30"/>
<circle cx="84" cy="101" r="0.4" fill="#8a451b" opacity="0.36"/>
<circle cx="63" cy="81" r="0.8" fill="#fff0bb" opacity="0.35"/>
<circle cx="33" cy="43" r="0.8" fill="#fff0bb" opacity="0.24"/>
<circle cx="23" cy="73" r="0.6" fill="#8a451b" opacity="0.21"/>
<circle cx="0" cy="77" r="0.5" fill="#fff0bb" opacity="0.24"/>
<circle cx="58" cy="116" r="0.3" fill="#fff0bb" opacity="0.15"/>
<circle cx="89" cy="71" r="0.8" fill="#8a451b" opacity="0.16"/>
<circle cx="79" cy="125" r="1.1" fill="#fff0bb" opacity="0.22"/>
<circle cx="22" cy="91" r="1.0" fill="#8a451b" opacity="0.17"/>
<circle cx="41" cy="20" r="0.8" fill="#8a451b" opacity="0.26"/>
<circle cx="75" cy="115" r="1.0" fill="#fff0bb" opacity="0.37"/>
<circle cx="2" cy="96" r="0.8" fill="#fff0bb" opacity="0.35"/>
<circle cx="0" cy="76" r="1.1" fill="#8a451b" opacity="0.14"/>
<circle cx="5" cy="28" r="0.9" fill="#fff0bb" opacity="0.14"/>
<circle cx="85" cy="97" r="0.9" fill="#8a451b" opacity="0.34"/>
<circle cx="32" cy="9" r="0.6" fill="#fff0bb" opacity="0.30"/>
<circle cx="80" cy="34" r="0.8" fill="#8a451b" opacity="0.21"/>
<circle cx="56" cy="28" r="0.8" fill="#8a451b" opacity="0.16"/>
<circle cx="74" cy="13" r="1.0" fill="#8a451b" opacity="0.33"/>
<circle cx="44" cy="28" r="0.3" fill="#8a451b" opacity="0.13"/>
<circle cx="6" cy="91" r="0.8" fill="#8a451b" opacity="0.25"/>
<circle cx="4" cy="0" r="1.0" fill="#fff0bb" opacity="0.11"/>
<circle cx="1" cy="125" r="0.4" fill="#fff0bb" opacity="0.22"/>
<circle cx="14" cy="106" r="0.8" fill="#fff0bb" opacity="0.23"/>
<circle cx="73" cy="104" r="0.3" fill="#8a451b" opacity="0.15"/>
<circle cx="2" cy="72" r="0.9" fill="#8a451b" opacity="0.34"/>
<circle cx="23" cy="77" r="0.7" fill="#fff0bb" opacity="0.26"/>
<circle cx="11" cy="19" r="0.3" fill="#8a451b" opacity="0.21"/>
<circle cx="40" cy="25" r="0.8" fill="#8a451b" opacity="0.31"/>
<circle cx="53" cy="119" r="0.5" fill="#8a451b" opacity="0.31"/>
<circle cx="47" cy="77" r="0.8" fill="#fff0bb" opacity="0.11"/>
<circle cx="41" cy="54" r="0.3" fill="#8a451b" opacity="0.32"/>
<circle cx="82" cy="119" r="0.7" fill="#fff0bb" opacity="0.37"/>
<circle cx="59" cy="50" r="0.8" fill="#8a451b" opacity="0.18"/>
<circle cx="70" cy="120" r="0.3" fill="#8a451b" opacity="0.11"/>
<circle cx="90" cy="60" r="0.5" fill="#8a451b" opacity="0.33"/>
<circle cx="56" cy="90" r="0.4" fill="#fff0bb" opacity="0.14"/>
<circle cx="75" cy="54" r="0.5" fill="#8a451b" opacity="0.28"/>
<circle cx="50" cy="50" r="0.8" fill="#8a451b" opacity="0.25"/>
<circle cx="5" cy="95" r="0.6" fill="#fff0bb" opacity="0.12"/>
<circle cx="61" cy="23" r="1.1" fill="#fff0bb" opacity="0.26"/>
<circle cx="9" cy="91" r="0.8" fill="#fff0bb" opacity="0.26"/>
<circle cx="30" cy="25" r="0.3" fill="#8a451b" opacity="0.24"/>
<circle cx="37" cy="99" r="0.8" fill="#fff0bb" opacity="0.33"/>
<circle cx="47" cy="61" r="0.6" fill="#8a451b" opacity="0.24"/>
<circle cx="66" cy="42" r="1.0" fill="#8a451b" opacity="0.11"/>
<circle cx="57" cy="32" r="0.8" fill="#8a451b" opacity="0.24"/>
<circle cx="32" cy="14" r="0.4" fill="#8a451b" opacity="0.11"/>
<circle cx="8" cy="53" r="1.0" fill="#fff0bb" opacity="0.33"/>
<circle cx="34" cy="17" r="1.0" fill="#8a451b" opacity="0.20"/>
<circle cx="1" cy="28" r="0.7" fill="#fff0bb" opacity="0.27"/>
<circle cx="9" cy="29" r="0.8" fill="#8a451b" opacity="0.37"/>
<circle cx="88" cy="113" r="0.9" fill="#8a451b" opacity="0.27"/>
<circle cx="49" cy="86" r="1.0" fill="#8a451b" opacity="0.29"/>
<circle cx="3" cy="83" r="0.3" fill="#8a451b" opacity="0.13"/>
<circle cx="18" cy="6" r="0.6" fill="#8a451b" opacity="0.35"/>
<circle cx="78" cy="19" r="1.1" fill="#8a451b" opacity="0.24"/>
<circle cx="61" cy="57" r="0.7" fill="#8a451b" opacity="0.19"/>
<circle cx="29" cy="15" r="0.6" fill="#8a451b" opacity="0.31"/>
<circle cx="35" cy="26" r="0.4" fill="#8a451b" opacity="0.31"/>
<circle cx="74" cy="124" r="0.8" fill="#8a451b" opacity="0.32"/>
<circle cx="17" cy="73" r="0.6" fill="#fff0bb" opacity="0.29"/>
<circle cx="51" cy="33" r="0.5" fill="#8a451b" opacity="0.26"/>
<circle cx="25" cy="44" r="0.9" fill="#8a451b" opacity="0.18"/>
<circle cx="85" cy="3" r="1.0" fill="#8a451b" opacity="0.12"/>
<circle cx="39" cy="38" r="0.6" fill="#fff0bb" opacity="0.16"/>
<g transform="translate(29 32) rotate(-34) scale(1)">
<ellipse rx="6" ry="3.7" fill="#af611b" opacity=".23"/>
<path d="M-5 0Q-1 4 5 0Q0 7 -5 0" fill="#ffdf98"/>
<path d="M-4 0Q-2 -3 4 -1L-1 1Z" fill="#985321"/>
</g>
<g transform="translate(33 29) rotate(-32) scale(0.45)">
<ellipse rx="6" ry="3.7" fill="#af611b" opacity=".23"/>
<path d="M-5 0Q-1 4 5 0Q0 7 -5 0" fill="#ffdf98"/>
<path d="M-4 0Q-2 -3 4 -1L-1 1Z" fill="#985321"/>
</g>
<g transform="translate(49 52) rotate(18) scale(0.7)">
<ellipse rx="6" ry="3.7" fill="#af611b" opacity=".23"/>
<path d="M-5 0Q-1 4 5 0Q0 7 -5 0" fill="#ffdf98"/>
<path d="M-4 0Q-2 -3 4 -1L-1 1Z" fill="#985321"/>
</g>
<g transform="translate(67 25) rotate(35) scale(0.52)">
<ellipse rx="6" ry="3.7" fill="#af611b" opacity=".23"/>
<path d="M-5 0Q-1 4 5 0Q0 7 -5 0" fill="#ffdf98"/>
<path d="M-4 0Q-2 -3 4 -1L-1 1Z" fill="#985321"/>
</g>
<g transform="translate(71 70) rotate(58) scale(1.1)">
<ellipse rx="6" ry="3.7" fill="#af611b" opacity=".23"/>
<path d="M-5 0Q-1 4 5 0Q0 7 -5 0" fill="#ffdf98"/>
<path d="M-4 0Q-2 -3 4 -1L-1 1Z" fill="#985321"/>
</g>
<g transform="translate(24 85) rotate(-48) scale(0.86)">
<ellipse rx="6" ry="3.7" fill="#af611b" opacity=".23"/>
<path d="M-5 0Q-1 4 5 0Q0 7 -5 0" fill="#ffdf98"/>
<path d="M-4 0Q-2 -3 4 -1L-1 1Z" fill="#985321"/>
</g>
<g transform="translate(47 110) rotate(-8) scale(0.85)">
<ellipse rx="6" ry="3.7" fill="#af611b" opacity=".23"/>
<path d="M-5 0Q-1 4 5 0Q0 7 -5 0" fill="#ffdf98"/>
<path d="M-4 0Q-2 -3 4 -1L-1 1Z" fill="#985321"/>
</g>
<g transform="translate(19 61) rotate(5) scale(0.43)">
<ellipse rx="6" ry="3.7" fill="#af611b" opacity=".23"/>
<path d="M-5 0Q-1 4 5 0Q0 7 -5 0" fill="#ffdf98"/>
<path d="M-4 0Q-2 -3 4 -1L-1 1Z" fill="#985321"/>
</g>
<g transform="translate(59 88) rotate(24) scale(0.45)">
<ellipse rx="6" ry="3.7" fill="#af611b" opacity=".23"/>
<path d="M-5 0Q-1 4 5 0Q0 7 -5 0" fill="#ffdf98"/>
<path d="M-4 0Q-2 -3 4 -1L-1 1Z" fill="#985321"/>
</g>
<g transform="translate(39 73) rotate(14) scale(0.55)">
<ellipse rx="6" ry="3.7" fill="#af611b" opacity=".23"/>
<path d="M-5 0Q-1 4 5 0Q0 7 -5 0" fill="#ffdf98"/>
<path d="M-4 0Q-2 -3 4 -1L-1 1Z" fill="#985321"/>
</g>
<g transform="translate(58 17) rotate(23) scale(0.4)">
<ellipse rx="6" ry="3.7" fill="#af611b" opacity=".23"/>
<path d="M-5 0Q-1 4 5 0Q0 7 -5 0" fill="#ffdf98"/>
<path d="M-4 0Q-2 -3 4 -1L-1 1Z" fill="#985321"/>
</g>
<g transform="translate(68 103) rotate(-36) scale(0.5)">
<ellipse rx="6" ry="3.7" fill="#af611b" opacity=".23"/>
<path d="M-5 0Q-1 4 5 0Q0 7 -5 0" fill="#ffdf98"/>
<path d="M-4 0Q-2 -3 4 -1L-1 1Z" fill="#985321"/>
</g>
</g>
</g>
</svg>`;
const tiles=[];
function tile(i,w,h,content){
 const src=content.startsWith('<svg')? content : svg(0,0,w,h,content);
 tiles[i]='<img width="224" height="224" src="data:image/svg+xml;base64,'+Buffer.from(src.replace('<svg ', '<svg viewBox="0 0 '+w+' '+h+'" preserveAspectRatio="none" ')).toString('base64')+'">';
}
// First two rows are the drink animation. Lift the surface as the cup fills.
for(let i=0;i<16;i++){
 const y=121-30*i/15;
 let m=machine.replace(/<path d="M51 101[\s\S]*?(?=<path d="M53 94)/,p=>{
 if(i===0)return '';
 if(i===15)p=p.replace(/<path d="M7[68] 7[67][^>]+\/>/g,'');
 return p.replace('M51 101','M'+(51+(y-101)/7)+' '+y).replace('L105 101','L'+(105-(y-101)/7)+' '+y)
 .replace('cy="101" rx="27"', 'cy="'+y+'" rx="'+(27-(y-101)/7)+'"')
 .replaceAll('V101','V'+y).replace('V100','V'+(y-1)).replace('cy="101"', 'cy="'+y+'"')
 .replace('<g fill="#ffffee"', '<g transform="translate(0 '+(y-101)+')" fill="#ffffee"');
 });
 tile(i,156,169,'<g transform="translate(0 5)">'+m+'</g>');
}
for(let n=0;n<=5;n++){
 const positions=[[],[[74,45]],[[43,45],[106,45]],[[14,45],[74,45],[134,45]],[[74,1],[14,45],[74,45],[134,45]],[[43,1],[106,1],[14,45],[74,45],[134,45]]][n];
 tile(16+n,201,150,tray.replace(/<use [^>]+\/>/g,'').replace('</defs>','</defs>'+positions.map(([x,y])=>'<use href="#portion" x="'+x+'" y="'+y+'"/>').join('')).replace('5/5',n+'/5'));
}
tile(22,94,135,potato);
tile(23,68,70,tray.slice(tray.indexOf('<defs>'),tray.indexOf('</defs>')+7)+'<use href="#portion" x="7" y="3"/>');
const basket=`<path d="M4 82L27 34Q31 26 45 26H157Q166 26 171 38L190 83L186 136Q185 147 174 147H20Q8 147 7 136Z" fill="url(#chrome)" stroke="#303038" stroke-width="3"/>
<path d="M5 81L29 34Q32 29 44 29H151Q163 29 167 39L188 82Q190 93 177 93H18Q3 93 5 81Z" fill="#c4c4c4" stroke="#fff" stroke-width="3"/>
<path d="M17 80L39 37H155L176 80Q175 84 164 84H25Z" fill="#524032" stroke="#656271" stroke-width="3"/>
<path d="M19 80L35 52H158L174 81Z" fill="url(#ju7)"/>
<defs><linearGradient id="ju7" x2="0" y2="1"><stop stop-color="#d36a01"/><stop offset="1" stop-color="#ffce1a"/></linearGradient></defs>
<path d="M39 76L44 33Q45 25 52 25H143Q151 25 151 34L157 76Z" fill="none" stroke="#605b5a" stroke-width="6"/>
<path d="M39 76L44 33Q45 25 52 25H143Q151 25 151 34L157 76Z" fill="none" stroke="#fff" stroke-width="2"/>
`+Array.from({length:13},(_,i)=>'<path d="M'+(48+i*8)+' 27v44" stroke="#999" stroke-width="2"/>').join('')+
'<path d="M43 38H149M41 48H151M40 58H152M39 68H153" fill="none" stroke="#dedad8" stroke-width="2"/>'+
'<path d="M138 53L150 21L202 6" fill="none" stroke="#434244" stroke-width="8"/><path d="M158 19L202 6" stroke="#333" stroke-width="18" stroke-linecap="round"/><path d="M158 15L202 2" stroke="#aaa" stroke-width="4" stroke-linecap="round"/>'+
'<rect x="16" y="146" width="30" height="6" rx="3" fill="#333"/><rect x="147" y="146" width="30" height="6" rx="3" fill="#333"/>'+
[62,127].map((x,i)=>'<circle cx="'+x+'" cy="119" r="15" stroke="#6d330f" stroke-width="3" fill="'+(i?'#5ed419':'url(#orange)')+'"/><ellipse cx="'+(x-4)+'" cy="113" rx="7" ry="4" fill="white"/>').join('');
// Loose, hand-cut fries: vary length, thickness, angle and depth so the tray reads as a pile.
const friesPile=[
 [39,59,12,35,-24],[53,47,13,42,19],[68,62,12,31,-9],[84,45,13,46,12],
 [99,57,12,38,-21],[114,48,13,43,24],[128,62,12,32,-12],[143,50,12,40,16],
 [48,72,12,27,28],[64,70,13,31,-22],[79,69,12,28,17],[94,73,13,25,-7],
 [109,69,12,31,-27],[124,74,13,24,21],[139,68,12,29,-15],[154,70,11,27,9]
];
const sticks=friesPile.map(([x,y,w,h,a],i)=>'<rect x="'+x+'" y="'+y+'" width="'+w+'" height="'+h+'" rx="'+(w/2)+'" fill="'+(i%4===0?'#fcae16':'url(#gold)')+'" stroke="#c7780a" stroke-width="2" transform="rotate('+a+' '+(x+w/2)+' '+(y+h/2)+')"/>').join('');
tile(24,216,161,'<g transform="translate(0 5)">'+basket+'</g>');
tile(25,216,161,'<g transform="translate(0 5)">'+basket+sticks+'</g>');
tile(26,128,134,`<path d="M6 90L23 34L40 24L44 10L102 4L114 34L124 106L51 130L13 119Z" fill="#ffd99d" stroke="#83390c" stroke-width="4"/><path d="M12 112L37 43L51 129Z" fill="#d7904a"/><path d="M39 31L111 24L122 105L52 120Z" fill="#fff0c5"/><path d="M40 27L46 10L101 4L114 43L59 57Z" fill="#fff8e5" stroke="#c27535" stroke-width="3"/><path d="M84 30L92 41L106 44L96 56L97 70L82 65L69 71L70 56L60 45L76 42Z" fill="url(#red)" stroke="#a43817" stroke-width="3"/>`);
for(let i=0;i<2;i++)tile(27+i,160,100,`<g transform="${i?'translate(160 0) scale(-1 1)':''}">
<path d="M4 97Q47 32 155 3Q72 42 4 97" fill="#65edff" opacity=".48"/>
<path d="M5 96Q49 37 155 3Q73 35 5 96" fill="#fffde0"/>
<path d="M17 94Q63 46 142 18Q74 48 17 94" fill="#e0ffff"/>
<path d="M111 9L114 24L132 27L115 30L111 46L108 31L93 27L108 24Z M38 51L41 61L51 64L41 66L38 76L36 66L25 64L36 61Z" fill="white"/></g>`);
tile(29,138,60,'<g transform="translate(-28 -25)">'+sticks+'</g>');
tile(30,140,44,Array.from({length:16},(_,i)=>'<circle cx="'+(6+8*i)+'" cy="'+(10+i*i%25)+'" r="'+(i%5+2)+'" stroke="#fff" fill="#fff8a5" fill-opacity=".63"/>').join(''));
// A masked night visitor with a striped tail and a coin pouch.
tile(31,120,112,`<ellipse cx="60" cy="105" rx="51" ry="6" fill="#36162d" opacity=".36"/>
<g stroke="#23172d" stroke-width="3">
<path d="M49 88Q10 107 3 67Q1 52 17 55Q32 77 47 63Z" fill="#9588aa"/>
<path d="M8 80L25 64L32 66L17 89ZM26 93L39 68L46 72L39 95Z" fill="#302340"/>
<ellipse cx="63" cy="81" rx="29" ry="22" fill="#50376a"/>
<path d="M51 91Q26 86 32 104H56ZM77 89L76 104H101Q106 92 77 89Z" fill="#211931"/>
<path d="M27 40Q15 -5 45 12Q67 0 86 12Q116 -7 104 41Q112 73 70 76Q14 77 27 40" fill="#85799d"/>
<path d="M29 32Q15 47 24 58L46 68L67 58L86 68Q122 61 103 31L68 37Z" fill="#201d38"/>
<path d="M29 23Q57 6 101 22L106 35Q61 25 24 35Z" fill="#614684"/>
<path d="M35 65Q60 76 96 65L81 82L64 77L43 85Z" fill="#ff5248"/>
<path d="M87 72L82 63L104 65L100 73Q128 102 98 104Q65 104 87 72Z" fill="url(#gold)"/>
</g><path d="M38 41L59 49Q42 66 38 41M78 49L96 41Q94 66 78 49" fill="#ffe68c"/>
<ellipse cx="51" cy="50" rx="3" ry="5"/><ellipse cx="89" cy="50" rx="3" ry="5"/>
<path d="M61 56Q68 50 76 56L68 62Z" fill="#151330"/><path d="M83 74L103 74" stroke="#b5481d" stroke-width="5"/>
<circle cx="94" cy="89" r="9" fill="#e69322" stroke="#fff398" stroke-width="3"/>`);
fs.writeFileSync('Library/CounterAtlas.html','<!doctype html><style>body{margin:0;display:grid;grid-template-columns:repeat(8,224px)}</style>'+tiles.join(''));
