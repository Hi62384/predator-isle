"""Reference-led exterior thumbhole stock refinement; AWM game-art adaptation only."""
import math
from item_studio_snipers import _add, _awm_reference_finish, _barrel, _bolt, _buttpad, _ellipsoid, _guard, _irons, _metal, _receiver, _rounded_contour, _screw, _sling_stud, _stock, _trigger

def build_awm(api):
    w=api.weapon('AWMSniperRifle','AWM — fixed iron-only game variant','Historical & Hunting Rifles')
    # Classic AW-family thumbhole stock, not a modern accessory-rail chassis.
    # One continuous molded stock contour from fore-end through wrist to butt.
    stock=_stock(w,'Continuous_molded_thumbhole_stock',[
        (-.408,.020,-.008,.031),(-.385,.029,-.016,.046),(-.300,.031,-.025,.050),
        (-.190,.031,-.030,.051),(-.070,.029,-.032,.049),(.060,.028,-.035,.046),
        (.098,.027,-.074,.044),(.128,.029,-.117,.043),(.154,.030,-.123,.045),
        (.185,.031,-.119,.047),(.220,.031,-.108,.050),(.259,.030,-.091,.052),
        (.293,.029,-.066,.054),(.322,.028,-.061,.055),(.387,.028,-.064,.055),
        (.419,.028,-.067,.052),(.439,.028,-.106,.049),(.460,.026,-.110,.043)
        ],'polymer_green',sides=40,exponent=.60)
    from lane_military_realism import cut_visual_recess
    hole=[(.176,.004),(.192,.012),(.213,.010),(.238,-.003),(.260,-.023),
          (.268,-.042),(.258,-.060),(.240,-.068),(.218,-.060),(.197,-.042),(.181,-.020)]
    # Through cut is an external stock opening only, not firearm mechanics.
    cut_visual_recess(w,stock,'Thumbhole_stock_negative_space',_rounded_contour(hole,.20),-.040,.040)
    _stock(w,'Fixed cheekrest gently crowned',[(.424,.025,.036,.058),(.389,.028,.035,.067),(.315,.028,.039,.069),(.250,.026,.040,.063),(.207,.022,.039,.053)],'polymer_green',sides=28,exponent=.42)
    _buttpad(w,.460,-.113,.045,.030,'rubber')
    # Thin fixed stock spacers are integral to this one configuration.
    for y in [.442,.448]:
        _stock(w,'Butt spacer',[(y-.001,.029,-.110,.045),(y+.001,.029,-.110,.045)],'polymer',sides=24,exponent=.65)
    _receiver(w,.101,-.195,.071,.029,'blued',True)
    _barrel(w,-.173,-.745,.020,.014,.071,'steel_dark')
    _bolt(w,.073,.075,-.169,'Bolt',True)
    # Larger AWM bolt knob and angular rear safety mark this as different from the sporter.
    _add(w,'Oversize tactical bolt knob',_ellipsoid((.049,.092,.043),(.012,.012,.013),10,24),'polymer','Bolt')
    _metal(w,'Rear bolt safety tab',[(.132,.074),(.105,.081),(.100,.090),(.128,.088)],.009,'steel',x=.017,bevel=.001)
    _metal(w,'AWM detachable magazine',[(.018,-.028),(-.108,-.028),(-.112,-.124),(.012,-.124)],.046,'steel_dark','Magazine',bevel=.0021)
    _metal(w,'Magazine floor plate',[(.020,-.119),(-.117,-.119),(-.117,-.130),(.020,-.130)],.051,'blued','Magazine',bevel=.001)
    for x in [-.0235,.0235]:
        _metal(w,'Magazine inset pressing',[(-.006,-.046),(-.086,-.046),(-.087,-.109),(-.007,-.109)],.0008,'blued','Magazine',x=x,bevel=.002)
    w.pivot('Magazine',(0,-.045,-.031),'Z','translation')
    _guard(w,.061,-.036,.081,.054,mat='polymer');_trigger(w,.058,-.036)
    _metal(w,'Triggerguard front reinforcement',[(-.010,-.035),(-.024,-.035),(-.021,-.081),(-.009,-.084)],.015,'polymer',bevel=.0014)
    # Fixed factory-style simple sights are an explicit game-art adaptation, no optic rail/mounts.
    _irons(w,.082,-.704,.071,'aperture')
    _stock(w,'Front sight integral collar',[(-.695,.017,.053,.088),(-.716,.017,.053,.088)],'blued',sides=24,exponent=.8)
    for side in [-1,1]:
        for y,z,xx in [(-.282,.010,.032),(-.164,.007,.031),(-.024,.004,.029),(.116,-.038,.029),(.376,.006,.027)]:
            _screw(w,'Molded stock fastening',side*xx,y,z,.0040,'steel_dark')
    # Recessed side seam / grip inserts add molded rather than box-like surface language.
    for x in [-.030,.030]:
        pass # Molded forearm relief is part of the continuous rounded shell.

    _sling_stud(w,'Rear stock swivel',.388,-.065);_sling_stud(w,'Forearm swivel',-.355,-.023)
    return _awm_reference_finish(w,notes='AWM/AW-family classic olive thumbhole-stock-inspired exterior, approx 1.22 m overall. Fixed unscoped iron-only game adaptation per request: the unusual added fixed irons are an explicit assumption, not represented as standard factory AWM issue. No scope, rail attachments, suppressor, bipod or configurable stock parts. Separate bolt, magazine and trigger visuals; source is not a functional engineering model.')

def build_all(api,only=None):
    assert only is None or set(only)=={'AWMSniperRifle'}
    return [build_awm(api)]
