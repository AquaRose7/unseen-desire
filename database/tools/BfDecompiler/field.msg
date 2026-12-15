[msg MSG_BLANK]
[s]...[n][w][e]

[sel YESNO_SEL top]
[s]Yes[e]
[s]No[e]

[sel SHOP_SEL top]
[s]Go to Marie[e]
[s]Daidara[e]
[s]Shiroku Store[e]
[s]Velvet Room[e]
[s]Go back home[e]
[s]Cancel[e]
[s]Debug Mode[e]

[msg SHOP_ORDER]
[s]Where will you go?[n][w][e]

[msg HELP_GOINTO_HOME_D]
[s]When you stop exploring and leave the[n]TV world, the time will automatically[n]advance to Evening.[n][w][e]
[s]You can fully recover HP and SP by[n]resting at home.[n][w][e]

[msg RETURN_HOME_OK]
[s]> Stop exploring for today?[n][w][e]

[msg KUMA_BYE_1 [Teddie]]
[s][bup 8 4 0 1]I see...[n][w][e]
[s][bup 8 1 0 1]Sayonara! Bye-bye! Come again soon![n][w][e]

[msg KUMA_BYE_2 [Teddie]]
[s][bup 8 1 0 1]As usual, everyone did great today![n]Well done![n][w][e]
[s]Let's all go home![n][w][e]

[msg KUMA_BYE_3 [Teddie]]
[s][bup 8 4 0 1]...Oh well.[n][w][e]
[s][bup 8 1 0 1]Let's try even harder tomorrow![n][w][e]

[msg KUMA_BYE_4 [Teddie]]
[s][bup 8 4 0 1]...Are we going back?[n][w][e]
[s]Okay... then I'll go back too.[n][w][e]

[msg KUMA_BYE_TOMB [Teddie]]
[s][bup 8 1 0 1]Let's go back.[n][w][e]

[sel TOMB_SEL top]
[s]Return to the entrance[e]
[s]Daidara[e]
[s]Shiroku Store[e]
[s]Velvet Room[e]
[s]Go back home[e]
[s]Cancel[e]

[msg TOMB_ORDER]
[s]Where will you go?[n][w][e]

[sel LIQUEUR_SEL top]
[s]Return to the entrance[e]
[s]Cancel[e]

[sel ENTRANCE_SEL top]
[s]Return to the entrance[e]
[s]Cancel[e]
[s]Floor jump[e]

[msg ENTRANCE_ORDER]
[s]Where will you go?[n][w][e]

[msg STOP_RETURN_ENTRANCE [Yosuke]]
[s][bup 2 12 65535 1]Hey! We can't just leave Chie here![n][w][e]

[msg ITEM_TRANSFER]
[s]> Obtained [itemVar 3 65535 0].[n][w][e]

[msg KUMA_ITEM [Teddie]]
[s][bup 8 1 0 1]Oh, that's right![n][w][e]
[s]Take this with you.[n][w][e]

[msg KUMA_ITEM_ADD [Teddie]]
[s][bup 8 1 0 1]Take this too.[n][w][e]
[s]I gathered these all by myself.[n]You can have them, Sensei![n][w][e]

[msg ITEM_TRANSFER_ADD]
[s]> Obtained [var 3] each of [itemVar 3 65535 1][n]and [itemVar 3 65535 2].[n][w][e]

[msg KUMA_ITEM_RETURN [Teddie]]
[s][bup 8 2 0 1]If it becomes too tough to walk back,[n]use that to come back here.[n][w][e]

[msg RETRY_CHECK]
[s]> You can retry from the start of the[n]floor. What will you do?[n][w][e]

[sel RETRY_SEL top]
[s]Retry[e]
[s]Return to the title screen[e]

[msg DNG_ORDER_KUMA [Teddie]]
[s][f 0 4 255]What's up?[n][e]

[msg DNG_ORDER_RISE [Rise]]
[s][f 0 4 255]What's the matter, Senpai?[n][e]

[sel DUNGEON_SEL top]
[s]Talk to the others[e]
[s]Talk to Teddie[e]
[s]Talk to Rise[e]
[s]Change battle tactics[e]
[s]Move on to next floor[e]
[s]Return to previous floor[e]
[s]Return to entrance[e]
[s]Nothing[e]
[s]Debug mode[e]

[msg PARTY_RE_ORDER_KUMA [Teddie]]
[s][f 0 4 255]Are you done yet?[n][e]

[msg PARTY_RE_ORDER_RISE [Rise]]
[s][f 0 4 255]Is that all?[n][e]

[sel PARTY_SEL top]
[s]Yosuke ([var 0])[e]
[s]Chie ([var 1])[e]
[s]Yukiko ([var 2])[e]
[s]Kanji ([var 3])[e]
[s]Naoto ([var 4])[e]
[s]Teddie ([var 5])[e]
[s]Never mind[e]

[sel ORDER_SEL top]
[s]Act Freely[e]
[s]Full Assault[e]
[s]Conserve SP[e]
[s]Heal/Support[e]
[s]Direct Commands[e]
[s]Don't change tactics[e]

[sel TALK_SEL top]
[s]Yosuke[e]
[s]Chie[e]
[s]Yukiko[e]
[s]Kanji[e]
[s]Naoto[e]
[s]Teddie[e]
[s]Rise[e]
[s]Never mind[e]

[msg ORDER_YOSUKE [Yosuke]]
[s][bup 2 10 65535 1]Oh, me? What should I do?[n]   (Current tactic: [clr 1][var 0][clr 0])[n][w][e]

[msg ORDER_OK_YOSUKE [Yosuke]]
[s][bup 2 10 65535 1]Okay, gotcha.[n][w][e]

[msg ORDER_CHIE [Chie]]
[s][bup 3 10 65535 1]Huh, me? What should I do?[n]   (Current tactic: [clr 1][var 1][clr 0])[n][w][e]

[msg ORDER_OK_CHIE [Chie]]
[s][bup 3 10 65535 1]Okay. Leave it to me![n][w][e]

[msg ORDER_YUKIKO [Yukiko]]
[s][bup 4 20 65535 1]Hm? What should I do?[n]   (Current tactic: [clr 1][var 2][clr 0])[n][w][e]

[msg ORDER_OK_YUKIKO [Yukiko]]
[s][bup 4 20 65535 1]Alright, I understand![n][w][e]

[msg ORDER_KANJI [Kanji]]
[s][bup 6 10 65535 1]How you want me to do this?[n]   (Current tactic: [clr 1][var 3][clr 0])[n][w][e]

[msg ORDER_OK_KANJI [Kanji]]
[s][bup 6 10 65535 1]Gotcha![n][w][e]

[msg ORDER_NAOTO [Naoto]]
[s][bup 7 10 65535 1]How shall I proceed?[n]   (Current tactic: [clr 1][var 4][clr 0])[n][w][e]

[msg ORDER_OK_NAOTO [Naoto]]
[s][bup 7 10 65535 1]Very well, I understand![n][w][e]

[msg ORDER_KUMA [Teddie]]
[s][bup 8 1 0 1]Did you call me?[n]   (Current tactic: [clr 1][var 5][clr 0])[n][w][e]

[msg ORDER_OK_KUMA [Teddie]]
[s][bup 8 1 0 1]Roger that![n][w][e]

[msg TALK_YOSUKE_CHIE [Yosuke]]
[s][bup 2 12 65535 1]Geez, that girl...[n][w][e]
[s]Let's hurry after her, [fName]![n][w][e]

[msg TALK_YOSUKE_YUKIKO [Yosuke]]
[s][bup 2 13 65535 1]I want to save her as fast as we can...[n]But let's be careful, [fName].[n][w][e]

[msg TALK_YOSUKE_YUKIKO_C [Yosuke]]
[s][bup 2 10 65535 1]This place is huge... What's going[n]on here?[n][w][e]
[s][bup 2 11 65535 1]It's bizarre on so many levels...[n][w][e]

[msg TALK_YOSUKE_KANJI_1 [Yosuke]]
[s][bup 2 15 65535 1]Man, it's so hot in here. Bad enough[n]that I can barely see...[n][w][e]
[s]By the way, I keep hearing something...[n][w][e]
[s][bup 2 14 65535 1]......[n][w][e]
[s]I-I must be imagining it. Y-Yeah...[n][w][e]

[msg TALK_YOSUKE_KANJI_2 [Yosuke]]
[s][bup 2 12 65535 1]Hey, what about Kanji?[n]He's not here, right?[n][w][e]

[msg TALK_YOSUKE_RISE_1 [Yosuke]]
[s][bup 2 10 65535 1]This lighting and atmosphere... It really[n]feels like a nightclub...[n][w][e]
[s]......[n][w][e]
[s][bup 2 15 65535 1]Uh, not that my hopes are up or anything![n][w][e]

[msg TALK_YOSUKE_RISE_2 [Yosuke]]
[s][bup 2 10 65535 1]I'm gonna let you lead, and I'm sure[n]there's a reason you came here...[n][w][e]
[s]But I don't really know what it is.[n]We really should be somewhere else...[n][w][e]

[msg TALK_YOSUKE_MITSUO [Yosuke]]
[s][bup 2 13 65535 1]Wow... it's exactly like a game, huh?[n][w][e]
[s][bup 2 12 65535 1]C'mon, [fName], let's hurry.[n]We'll set a speedrun record through[n]this place![n][w][e]

[msg TALK_YOSUKE_MITSUO_C [Yosuke]]
[s][bup 2 10 65535 1]Everything will be fine now, right...?[n][w][e]
[s][bup 2 11 65535 1]Haha, then we can kick back and enjoy[n]the summer![n][w][e]
[s][bup 2 13 65535 1]...Though that tends to be the busy[n]season at Junes...[n][w][e]

[msg TALK_YOSUKE_NAOTO [Yosuke]]
[s][bup 2 10 65535 1]You know, this is a real surprise.[n][w][e]
[s]I'd expect something like this from a kid,[n]but it didn't seem like something Naoto[n]would be into...[n][w][e]
[s]Well, I guess you can't judge people[n]by how they look. This must be how he[n]really is.[n][w][e]

[msg TALK_YOSUKE_NAMATAME [Yosuke]]
[s][bup 2 13 65535 1]...It's pretty complicated.[n][w][e]
[s]She always seemed so happy, but I wonder[n]if she was actually lonely inside.[n][w][e]
[s]...Of course she was, huh?[n]She's still so young...[n][w][e]

[msg TALK_YOSUKE_NAMATAME_C [Yosuke]]
[s][bup 2 10 65535 1]...Worrying ourselves sick about her[n]won't do us any good.[n][w][e]
[s]I know you can't put it behind you[n]that easily, but...[n][w][e]
[s][bup 2 11 65535 1]It'll all turn out okay! We've made it[n]this far with no problems, right?[n][w][e]

[msg TALK_YOSUKE_ADACHI [Yosuke]]
[s][bup 2 12 65535 1]I can't forgive what he did...[n][w][e]
[s]I'm going to knock that bastard flat![n][w][e]

[msg TALK_YOSUKE_LAST [Yosuke]]
[s][bup 2 12 65535 1]Ugh, what a bitch![n][w][e]
[s]Who does she think she is!?[n]I'll make her eat those words![n][w][e]

[msg TALK_YOSUKE_MARY_OUT [Yosuke]]
[s][bup 2 10 65535 1]Huh? So what are we doing here?[n][w][e]

[msg TALK_YOSUKE_MARY_1 [Yosuke]]
[s][bup 2 12 65535 1]Hey, am I going crazy, or is something[n]strange? Where did this gear come from?[n][w][e]

[msg TALK_YOSUKE_MARY_2 [Yosuke]]
[s][bup 2 13 65535 1]This is tiring...[n]Can we keep it up...?[n][w][e]

[msg TALK_YOSUKE_MARY_3 [Yosuke]]
[s][bup 2 13 65535 1]She's the same as Kunino-sagiri and[n]Ameno-sagiri? What's going on here?[n][w][e]

[msg TALK_CHIE_YUKIKO [Chie]]
[s][bup 3 13 65535 1]Yukiko will be okay, right...?[n][w][e]

[msg TALK_CHIE_YUKIKO_C [Chie]]
[s][bup 3 13 65535 1]Yukiko still doesn't seem that well yet.[n]But she's okay now, right...?[n][w][e]
[s][bup 3 14 65535 1]Oh! I need to take notes for her while[n]she's out![n][w][e]
[s][bup 3 11 65535 1]I hope she can come back to school soon.[n][w][e]

[msg TALK_CHIE_KANJI_1 [Chie]]
[s][bup 3 13 65535 1]Urgh... This place is so clammy![n]I hate it![n][w][e]
[s][bup 3 12 65535 1]Let's rescue him quick and then get the[n]hell outta here! I think we can all[n]get behind that plan![n][w][e]

[msg TALK_CHIE_KANJI_2 [Chie]]
[s][bup 3 10 65535 1]Huh? Why here?[n]Aren't we going to rescue Kanji-kun?[n][w][e]

[msg TALK_CHIE_RISE [Chie]]
[s][bup 3 10 65535 1][fName]-kun, we're gonna power[n]through as fast as we can, got it!?[n][w][e]
[s]If you think of anything dirty...[n][w][e]
[s][bup 3 12 65535 1]I'm gonna kick your butt![n][w][e]

[msg TALK_CHIE_MITSUO [Chie]]
[s][bup 3 12 65535 1]We've finally got the killer cornered...[n]Only we can catch him...[n][w][e]
[s][bup 3 11 65535 1]Mmmm, I'm all fired up! Let's do our[n]best, [fName]-kun![n][w][e]

[msg TALK_CHIE_MITSUO_C [Chie]]
[s][bup 3 11 65535 1]The case is closed, so we're finally[n]free to relax and have some fun![n][w][e]
[s]So, what should I do first? I wanna go[n]everywhere... summer festivals with[n]fireworks, the community pool...[n][w][e]

[msg TALK_CHIE_NAOTO [Chie]]
[s][bup 3 13 65535 1]He said "body alteration," right?[n][w][e]
[s]Hrmmm...[n][w][e]
[s]Uhh, why though? Did I miss something?[n][w][e]

[msg TALK_CHIE_NAMATAME [Chie]]
[s][bup 3 12 65535 1]He's dead meat![n][w][e]
[s]I'll never forgive that bastard![n][w][e]

[msg TALK_CHIE_NAMATAME_C [Chie]]
[s][bup 3 10 65535 1]With Dojima-san in the hospital too,[n]aren't things tough for you right now,[n][fName]-kun?[n][w][e]
[s]If you ever feel like it's getting[n]too much for you, um, I'd be glad[n]to help out.[n][w][e]
[s][bup 3 11 65535 1]Don't worry! I'm sure they'll both get[n]better lickety-split![n][w][e]

[msg TALK_CHIE_ADACHI [Chie]]
[s][bup 3 12 65535 1]This is really the end, right?[n][w][e]
[s]C'mon, [fName]-kun![n]Let's do our best![n][w][e]

[msg TALK_CHIE_LAST [Chie]]
[s][bup 3 13 65535 1]I've been thinking about what she said.[n][w][e]
[s]It's really complicated, and I don't[n]get all of it... But I feel like I need[n]to think it over for myself.[n][w][e]

[msg TALK_CHIE_MARY_OUT [Chie]]
[s][bup 3 10 65535 1]Huh? What about Marie-chan?[n][w][e]

[msg TALK_CHIE_MARY_1 [Chie]]
[s][bup 3 13 65535 1]Why is all our stuff gone?[n]This never happened before.[n][w][e]

[msg TALK_CHIE_MARY_2 [Chie]]
[s][bup 3 12 65535 1]I don't know what's happening, but I'm[n]going! Don't worry, I'll do my best![n][w][e]

[msg TALK_CHIE_MARY_3 [Chie]]
[s][bup 3 12 65535 1][fName]-kun! I won't let Marie-chan die![n][w][e]

[msg TALK_YUKIKO_NO_MISSING [Yukiko]]
[s][bup 4 20 65535 1]You tend to forget, with the glasses on,[n]but the fog's as thick as ever...[n][w][e]
[s]It's kind of mysterious.[n][w][e]

[msg TALK_YUKIKO_KANJI [Yukiko]]
[s][bup 4 20 65535 1]...Kanji-kun's mother was smiling while[n]she tended the store...[n][w][e]
[s][bup 4 23 65535 1]But you could see the bags under[n]her eyes.[n][w][e]
[s]Hey, [fName]-kun... Let's act[n]fast and rescue him.[n][w][e]

[msg TALK_YUKIKO_RISE [Yukiko]]
[s][bup 4 23 65535 1]Something's been bothering me about[n]what the Shadow was saying...[n][w][e]
[s]Her "true self," huh...?[n][w][e]

[msg TALK_YUKIKO_MITSUO [Yukiko]]
[s][bup 4 20 65535 1]Only we can catch him...[n][w][e]
[s]We really can't afford to slip up.[n]The pressure's on us, but...[n][w][e]
[s][bup 4 21 65535 1]Let's do our best, [fName]-kun![n][w][e]

[msg TALK_YUKIKO_MITSUO_C [Yukiko]]
[s][bup 4 20 65535 1]I guess we don't need to come here so[n]often anymore...[n][w][e]
[s][bup 4 21 65535 1]I know I shouldn't be saying this,[n]but that's kind of sad.[n][w][e]

[msg TALK_YUKIKO_NAOTO [Yukiko]]
[s][bup 4 23 65535 1]Does this mean there's another culprit?[n]Then, who was the other one...?[n][w][e]
[s]There are so many things we don't[n]know about.[n][w][e]

[msg TALK_YUKIKO_NAMATAME [Yukiko]]
[s][bup 4 20 65535 1]Namatame's diary... It said that he was[n]going to "save" people, right?[n][w][e]
[s][bup 4 22 65535 1]This isn't saving people at all...[n]I wonder if Nanako-chan is okay...[n][w][e]

[msg TALK_YUKIKO_NAMATAME_C [Yukiko]]
[s][bup 4 20 65535 1]The fog here...[n][w][e]
[s][bup 4 23 65535 1]...I shouldn't think about it too much,[n]should I?[n][w][e]
[s]We've caught the culprit, so everything[n]will be okay... I think...[n][w][e]

[msg TALK_YUKIKO_ADACHI [Yukiko]]
[s][bup 4 22 65535 1]This is it. Let's all end this.[n][w][e]
[s]I'll do my share![n][w][e]

[msg TALK_YUKIKO_LAST [Yukiko]]
[s][bup 4 21 65535 1]At times like this, we all have to pull[n]ourselves together.[n][w][e]
[s]It's so strange... I never thought I'd[n]feel that way in this world.[n][w][e]

[msg TALK_YUKIKO_MARY_OUT [Yukiko]]
[s][bup 4 20 65535 1]Huh? Why are we here?[n]What about Marie-chan?[n][w][e]

[msg TALK_YUKIKO_MARY_1 [Yukiko]]
[s][bup 4 20 65535 1]Flower petals are snowing here, too...[n][w][e]

[msg TALK_YUKIKO_MARY_2 [Yukiko]]
[s][bup 4 23 65535 1]We won't lose spirit if we don't fight.[n]But there's no avoiding it, is there...?[n][w][e]

[msg TALK_YUKIKO_MARY_3 [Yukiko]]
[s][bup 4 23 65535 1]Marie-chan is the same as those fog monsters...[n]I can't believe it...[n][w][e]

[msg TALK_KANJI_NO_MISSING [Kanji]]
[s][bup 6 10 65535 1]Heheh. It's kinda... nice.[n][w][e]
[s]All this stuff about getting stronger,[n]and protecting the town and junk...[n][w][e]

[msg TALK_KANJI_RISE [Kanji]]
[s][bup 6 10 65535 1]I was like that too, huh?[n][w][e]
[s][bup 6 12 65535 1]Well, I ain't gonna let it happen again![n]I got a debt to settle with you guys![n][w][e]

[msg TALK_KANJI_MITSUO [Kanji]]
[s][bup 6 12 65535 1]Dammit! What an asshole...[n][w][e]
[s]We gotta get even with him...[n][w][e]

[msg TALK_KANJI_MITSUO_C [Kanji]]
[s][bup 6 11 65535 1]Looks like we can just have fun from[n]here on out! Heh, I wonder what I[n]should do.[n][w][e]
[s]Anyways, I've got a few kindsa material[n]left over, so...[n][w][e]
[s][bup 6 14 65535 1]Uh, n-nothing... You didn't hear nothin'![n][w][e]

[msg TALK_KANJI_NAOTO [Kanji]]
[s][bup 6 12 65535 1]Dammit![n][w][e]
[s]We have to hurry and rescue him...[n][w][e]

[msg TALK_KANJI_NAMATAME [Kanji]]
[s][bup 6 10 65535 1]I hate the police, but...[n][w][e]
[s][bup 6 13 65535 1]After watching Dojima-san, well...[n][w][e]
[s][bup 6 12 65535 1]Senpai! Let's get Nanako-chan back[n]home safe and sound![n][w][e]

[msg TALK_KANJI_NAMATAME_C [Kanji]]
[s][bup 6 10 65535 1]C'mon, now ain't the time for chit-chat.[n]I can't think of anything to talk about[n]that ain't morbid anyways...[n][w][e]
[s]...You promise me that, and I'll help[n]you search this place all you want.[n][w][e]

[msg TALK_KANJI_ADACHI [Kanji]]
[s][bup 6 12 65535 1]So we were being used the whole time,[n]huh? Son of a bitch! I'm beyond pissed![n][w][e]
[s]I'm no Chie-senpai, but I'm gonna bash[n]in his face with everythin' I got![n][w][e]

[msg TALK_KANJI_LAST [Kanji]]
[s][bup 6 10 65535 1]...So this is the real end of the road.[n]That goes for the case, too...[n][w][e]
[s][bup 6 11 65535 1]But now ain't the time to think about[n]that stuff! Let's go crush that smart-[n]assed bastard![n][w][e]

[msg TALK_KANJI_MARY_OUT [Kanji]]
[s][bup 6 13 65535 1]I'm following your orders, but are you[n]sure it's okay for us to be here...?[n][w][e]

[msg TALK_KANJI_MARY_1 [Kanji]]
[s][bup 6 13 65535 1]I wasn't carrying this weapon before.[n]What the hell's going on...?[n][w][e]

[msg TALK_KANJI_MARY_2 [Kanji]]
[s][bup 6 12 65535 1]But, we're not losing health, right?[n]So all we gotta do is whack 'em![n][w][e]

[msg TALK_KANJI_MARY_3 [Kanji]]
[s][bup 6 13 65535 1]Dammit! She serious about killing herself?[n]Are we not able to stop her?[n][w][e]

[msg TALK_KUMA_NO_MISSING [Teddie]]
[s][bup 8 3 0 1]I'm gonna power up to reach new heights[n]in the Legend of Teddie![n][w][e]
[s]First off, since we're dealing with[n]Shadows... I'm gonna Shadow box![n][w][e]
[s][bup 8 2 0 1]...Teehee.[n][w][e]

[msg TALK_KUMA_MITSUO [Teddie]]
[s][bup 8 1 0 1]My Persona's all powered up! I can't[n]wait to catch this guy![n][w][e]
[s][bup 8 3 0 1]Once this is over, it'll finally get[n]peaceful here! I'm gonna do my best![n][w][e]

[msg TALK_KUMA_MITSUO_C [Teddie]]
[s][bup 8 1 0 1]Do we get a loooong vacation now?[n]If so, then...[n][w][e]
[s]You have the perfect opportunity to[n]come and play with me![n][w][e]
[s]C'mon, Sensei! You gotta use all your[n]strength so we can have fun together![n][w][e]

[msg TALK_KUMA_NAOTO [Teddie]]
[s][bup 8 4 0 1]Body alterations...[n][w][e]
[s]...If I wasn't Teddie anymore, that[n]means this body wouldn't be Teddie's,[n]so I'd be...[n][w][e]
[s].........[n][w][e]
[s][bup 8 1 0 1]Now I'm all confused.[n][w][e]

[msg TALK_KUMA_NAMATAME [Teddie]]
[s][bup 8 4 0 1]Sensei... She'll be okay, right?[n]Right?[n][w][e]
[s]Nana-chan... We're coming to rescue you[n]as fast as we can...![n][w][e]

[msg TALK_KUMA_NAMATAME_C [Teddie]]
[s][bup 8 4 0 1].........[n][w][e]
[s]Hey, Sensei.[n][w][e]
[s]Nana-chan will get better, right?[n][w][e]

[msg TALK_KUMA_ADACHI [Teddie]]
[s][bup 8 3 0 1]That Adachy-baby![n][w][e]
[s]I'm gonna get him good![n][w][e]

[msg TALK_KUMA_LAST [Teddie]]
[s][bup 8 3 0 1]This really is the end![n][w][e]

[msg TALK_KUMA_MARY_OUT [Teddie]]
[s][bup 8 1 0 1]Whaaa? What about Emmy-chan?[n][w][e]

[msg TALK_KUMA_MARY_1 [Teddie]]
[s][bup 8 3 0 1]Let's go, Sensei! We'll save Emmy-chan![n][w][e]

[msg TALK_KUMA_MARY_2 [Teddie]]
[s][bup 8 1 0 1]It'll all work out in the end.[n]Right, Sensei?[n][w][e]

[msg TALK_KUMA_MARY_3 [Teddie]]
[s][bup 8 4 0 1]If Emmy-chan doesn't die, the[n]world will disappear? Sensei,[n]what are we going to do...?[n][w][e]

[msg TALK_NAOTO_NO_MISSING [Naoto]]
[s][bup 7 10 65535 1]A world inside the TV...[n][w][e]
[s]Why would such a place exist?[n][w][e]

[msg TALK_NAOTO_NAMATAME [Naoto]]
[s][bup 7 12 65535 1]Let's hurry![n][w][e]
[s]I have a bad feeling about this.[n][w][e]

[msg TALK_NAOTO_NAMATAME_C [Naoto]]
[s][bup 7 13 65535 1]......[n][w][e]
[s][bup 7 10 65535 1]I'm sorry... I don't know what to say...[n][w][e]
[s]Um...[n][w][e]
[s][bup 7 13 65535 1]I'm sure she'll get better in no time.[n][w][e]

[msg TALK_NAOTO_ADACHI [Naoto]]
[s][bup 7 10 65535 1]We could've reached this conclusion[n]much sooner... The clues were[n]all there...[n][w][e]
[s]...But there's no use fretting over[n]what's been done.[n][w][e]
[s][bup 7 12 65535 1]Let's go, [fName]-san.[n]We'll solve the case for sure this time![n][w][e]

[msg TALK_NAOTO_LAST [Naoto]]
[s][bup 7 11 65535 1]No matter how much we ponder it...[n]We'll never understand why these[n]events happened.[n][w][e]
[s]Let's go.[n][w][e]
[s]We know where our answers lie...[n]Right, [fName]-san?[n][w][e]

[msg TALK_NAOTO_MARY_OUT [Naoto]]
[s][bup 7 13 65535 1]I trust you have your reasons, but...[n]I am worried about over there...[n][w][e]

[msg TALK_NAOTO_MARY_1 [Naoto]]
[s][bup 7 13 65535 1]If this is her will, then this is one[n]troublesome place...[n][w][e]

[msg TALK_NAOTO_MARY_2 [Naoto]]
[s][bup 7 13 65535 1]Depleting our energy every time we[n]fight... This is a difficult battle...[n][w][e]

[msg TALK_NAOTO_MARY_3 [Naoto]]
[s][bup 7 10 65535 1]At any rate, let's chase after her.[n]We can't leave her like this.[n][w][e]

[msg TALK_H_KUMA_NO_MISSING [Teddie]]
[s]It's not dangerous today and everyone's[n]here. So I'm kinda happy.[n][w][e]
[s]Oh, but don't push yourself too hard![n]Come back when you can't go on anymore![n][w][e]

[msg TALK_H_KUMA_CHIE [Teddie]]
[s]I wonder how far in she went...[n]She doesn't have glasses on! It's too[n]dangerous for her in there![n][w][e]

[msg TALK_H_KUMA_YUKIKO [Teddie]]
[s]I've been wondering all this time...[n][w][e]
[s]What's "scoring a hot stud"...?[n][w][e]

[msg TALK_H_KUMA_KANJI_1 [Teddie]]
[s]My fur's getting matted from all this[n]moisture...[n][w][e]

[msg TALK_H_KUMA_KANJI_2 [Teddie]]
[s]Huh? You okay about Kanji?[n][w][e]

[msg TALK_H_KUMA_RISE [Teddie]]
[s]Strip... like what zebras have...[n][w][e]

[msg TALK_H_RISE_NO_MISSING [Rise]]
[s]Mmmm, it's nice not to be so pressured.[n][w][e]
[s]But we'll be in trouble if we let our[n]guard down against the Shadows.[n][w][e]
[s]If you get tired, Senpai, we should go[n]back to the entrance right away![n][w][e]

[msg TALK_H_RISE_MITSUO [Rise]]
[s]We're gonna catch him no matter what![n][w][e]
[s]This is my first time on the job...[n]But I'll do my best! Leave the support[n]to me![n][w][e]

[msg TALK_H_RISE_MITSUO_C [Rise]]
[s]Summer vacation, huh...? I think this[n]is the longest break I've ever had![n][w][e]
[s]The case has been solved, and I've got[n]all my senpai around! This'll be great![n][w][e]

[msg TALK_H_RISE_NAOTO [Rise]]
[s]There's so many things I need to[n]tell him...[n][w][e]
[s]So please, Senpai, let's rescue him[n]no matter what it takes.[n][w][e]
[s]I'll do my part![n][w][e]

[msg TALK_H_RISE_NAMATAME [Rise]]
[s]She's so little... I wonder if she'll[n]be okay in a place like this...[n][w][e]
[s]And something's been bothering me for[n]a while now...[n][w][e]
[s]Let's hurry and find her.[n][w][e]

[msg TALK_H_RISE_NAMATAME_C [Rise]]
[s]Senpai...[n][w][e]
[s]Mmmm, never mind.[n]What should we do today?[n][w][e]

[msg TALK_H_RISE_ADACHI [Rise]]
[s]Senpai... I'll find him no matter what![n][w][e]
[s]We've got Teddie and the others with us![n]Let's all take him down together![n][w][e]

[msg TALK_H_RISE_LAST [Rise]]
[s]Let's do our best, Senpai![n][w][e]

[msg TALK_H_RISE_MARY_OUT [Rise]]
[s]I'm worried about Marie-chan...[n]But I'll leave the decisions to you.[n][w][e]

[msg TALK_H_RISE_MARY_1 [Rise]]
[s]What is this feeling...? I feel uneasy...[n][w][e]

[msg TALK_H_RISE_MARY_2 [Rise]]
[s]Each battle depletes this much...?[n]What are we to do...?[n][w][e]

[msg TALK_H_RISE_MARY_3 [Rise]]
[s]Did you see Marie-chan's eyes, Senpai?[n]Is she really an enemy?[n][w][e]

[msg YOSUKE_YA_1 [Yosuke]]
[s][bup 2 11 65535 1]It's kinda awesome that now even Yukiko[n]can use a Persona![n][w][e]

[msg CHIE_YA_1 [Chie]]
[s][bup 3 11 65535 1]Yukiko's joined the team... I'm a little[n]worried for her, but it's still cool![n][w][e]

[msg YUKIKO_YA_1 [Yukiko]]
[s][bup 4 20 65535 1]Even though it's my own power, I can't[n]quite get used to it...[n][w][e]
[s]I'll get the hang of it eventually,[n]so just give me time![n][w][e]

[msg KUMA_YA_1 [Teddie]]
[s]Heehee, I'm all for more girls joining[n]the team![n][w][e]
[s]Carry on, I say![n][w][e]

[msg YOSUKE_YA_2 [Yosuke]]
[s][bup 2 10 65535 1]That reminds me, how's Nanako-chan?[n][w][e]
[s]I mean, you know... She's home alone[n]whenever you're not around, right?[n][w][e]
[s][bup 2 11 65535 1]You don't have to act like it's a big[n]deal, y'know. Let's all play with her[n]again sometime![n][w][e]

[msg CHIE_YA_2 [Chie]]
[s][bup 3 10 65535 1]Maaan... I could really go for the[n]Meat Lovers Combo right about now...[n][w][e]
[s][bup 3 11 65535 1]Let's go to Junes again with the guys.[n]We'll make sure to invite Nanako-chan too![n][w][e]

[msg YUKIKO_YA_2 [Yukiko]]
[s][bup 4 21 65535 1]Nanako-chan's so cute. I wish I had[n]a younger sister, too...[n][w][e]
[s]I'm sure you're happy she's so attached[n]to you, right [fName]-kun?[n][w][e]

[msg YOSUKE_YA_3 [Yosuke]]
[s][bup 2 13 65535 1]That stuff's coming up soon...[n][w][e]
[s]Ugh, I seriously hate 'em. My dad gets[n]all obnoxious about it, too.[n][w][e]
[s][bup 2 10 65535 1]I take it you don't have much[n]time to study if you come here,[n]right, [fName]?[n][w][e]

[msg CHIE_YA_3 [Chie]]
[s][bup 3 12 65535 1]Well then, let's do our best to explore[n]every nook and cranny of this place[n]today! Let's leave no stone unturned![n][w][e]
[s]......[n][w][e]
[s][bup 3 13 65535 1]It feels really awkward being at home[n]before exams...[n][w][e]

[msg YUKIKO_YA_3 [Yukiko]]
[s][bup 4 20 65535 1]By the way, [fName]-kun...[n][w][e]
[s]It was your idea to explore this place[n]today, but are you prepared for the[n]exams coming up?[n][w][e]
[s]It's kind of depressing that they're[n]so soon. I need to go over my notes...[n][w][e]

[msg YOSUKE_YA_4 [Yosuke]]
[s][bup 2 11 65535 1]Well then, let's start fresh and do our[n]best![n][w][e]
[s][bup 2 13 65535 1]Just as long as I can forget about[n]classic lit... Please, anything but[n]that...[n][w][e]

[msg CHIE_YA_4 [Chie]]
[s][bup 3 11 65535 1]Man, I wonder why it feels so great[n]when exams are over![n][w][e]
[s]Could this be the reason we study?[n][w][e]
[s]Well, let's leave that aside and keep[n]training our butts off![n][w][e]

[msg YUKIKO_YA_4 [Yukiko]]
[s][bup 4 21 65535 1]The exams went well for me, so it's[n]back to exploring. Let's keep at it![n][w][e]
[s]At any rate... Doesn't everyone seem[n]so happy?[n][w][e]
[s]I wonder if something good happened[n]to them.[n][w][e]

[msg KUMA_YA_4 [Teddie]]
[s]Everyone seems different than usual.[n][w][e]
[s]Did I miss something?[n][w][e]

[msg YOSUKE_KA_1 [Yosuke]]
[s][bup 2 11 65535 1]Haha, he's a scary guy when you're on[n]his bad side, but he's definitely a good[n]guy to have on your team.[n][w][e]
[s][bup 2 10 65535 1]...I dunno about that weapon, though.[n][w][e]

[msg CHIE_KA_1 [Chie]]
[s][bup 3 10 65535 1]Kanji-kun's Persona is pretty strong...[n][w][e]
[s][bup 3 12 65535 1]Hm, does that make him my rival?[n]I won't let a noob beat me![n][w][e]

[msg YUKIKO_KA_1 [Yukiko]]
[s][bup 4 20 65535 1]Kanji-kun seems so full of life.[n][w][e]
[s][bup 4 21 65535 1]...I can understand how he feels.[n]I was like that before, too.[n][w][e]

[msg KANJI_KA_1 [Kanji]]
[s][bup 6 10 65535 1]This power's called "Persona," yeah?[n][w][e]
[s]Man, it's a real trip.[n][w][e]

[msg KUMA_KA_1 [Teddie]]
[s]Senpai!! Could you tell him to keep his[n]hands off me!?[n][w][e]
[s]Every time I let my guard down...[n]I can sense someone behind me...![n][w][e]

[msg YOSUKE_KA_2 [Yosuke]]
[s][bup 2 14 65535 1]Oh crap...[n][w][e]
[s]I forgot I was supposed to go get my[n]stuff at the dry cleaners...[n][w][e]
[s][bup 2 10 65535 1]It's such a hassle to change uniforms[n]depending on the season... Though at[n]least the summer outfits are nice.[n][w][e]

[msg CHIE_KA_2 [Chie]]
[s][bup 3 11 65535 1]It's almost the time of year to change[n]uniforms. I gotta go dig out my sailor[n]uniform![n][w][e]
[s]Y'know, I like the summer clothes![n]They're so easy to move around in![n][w][e]

[msg YUKIKO_KA_2 [Yukiko]]
[s][bup 4 20 65535 1]Are you all ready to change uniforms?[n][w][e]
[s]It must be tough having to do all those[n]things by yourself, [fName]-kun.[n][w][e]
[s]At our house, my mother stays pretty[n]on top of things like that...[n][w][e]

[msg KANJI_KA_2 [Kanji]]
[s][bup 6 10 65535 1]Huh?[n][w][e]
[s]Changing uniforms? Oh yeah, they[n]mentioned something like that...[n][w][e]
[s]......[n][w][e]
[s]...Like it even matters to me.[n][w][e]

[msg YOSUKE_KA_3 [Yosuke]]
[s][bup 2 11 65535 1]Isn't this great?[n][w][e]
[s]The girls are wearing lighter clothes...[n]It really starts to hit you that[n]summer's just around the corner![n][w][e]

[msg CHIE_KA_3 [Chie]]
[s][bup 3 11 65535 1]Isn't this like the first time I've seen[n]you in white, [fName]-kun?[n][w][e]
[s]I guess changing uniforms is worth it[n]sometimes. *chuckle*[n][w][e]

[msg YUKIKO_KA_3 [Yukiko]]
[s][bup 4 24 65535 1]Huh? Aren't I hot...?[n][w][e]
[s]......[n][w][e]
[s][bup 4 20 65535 1]W-Well... the sleeves are short, right?[n]And it's not a knit either...[n][w][e]

[msg KANJI_KA_3 [Kanji]]
[s][bup 6 10 65535 1]When I wore my regular uniform to school,[n]the teachers kept giving me shit...[n][w][e]
[s]Who cares what people wear, huh?[n][w][e]

[msg KUMA_KA_3 [Teddie]]
[s]They're so cute! All the girls have[n]changed their outfits![n][w][e]
[s]Huh?[n][w][e]
[s]I don't pay attention to the guys.[n][w][e]

[msg YOSUKE_KA_4 [Yosuke]]
[s][bup 2 13 65535 1]......[n][w][e]
[s]Hey... were you okay after that?[n][w][e]
[s]Geez... I only had one bite, but there[n]was some extra ingredient that was more[n]than I could handle...[n][w][e]

[msg CHIE_KA_4 [Chie]]
[s][bup 3 11 65535 1]The school campout was so much fun![n][w][e]
[s][bup 3 14 65535 1]...D-Don't look at me like that.[n]I mean, I'm sorry about everything...[n][w][e]
[s]But hasn't it been long enough that we[n]can all laugh about it now?[n][w][e]
[s][bup 3 11 65535 1]...I'll take that as a no.[n][w][e]

[msg YUKIKO_KA_4 [Yukiko]]
[s][bup 4 21 65535 1]The school campout was hectic...[n]but that just made it more fun![n][w][e]
[s]You didn't think so, [fName]-kun?[n][w][e]

[msg KANJI_KA_4 [Kanji]]
[s][bup 6 15 65535 1]Hah-choo![n][w][e]
[s][bup 6 10 65535 1]Urgh, it really was too early to go[n]swimming...[n][w][e]
[s]I'm all stiff, too... Probably 'cause[n]I had to sleep on the damn ground...[n][w][e]

[msg YOSUKE_RA_1 [Yosuke]]
[s][bup 2 10 65535 1]I never dreamed that Risette would join[n]our group...[n][w][e]
[s][bup 2 11 65535 1]You're at least a little happy, right?[n][w][e]

[msg CHIE_RA_1 [Chie]]
[s][bup 3 14 65535 1]An idol who can use a Persona...[n]Isn't that wild!?[n][w][e]
[s][bup 3 11 65535 1]Teddie can fight now too, so that might[n]make battles easier for us.[n][w][e]

[msg YUKIKO_RA_1 [Yukiko]]
[s][bup 4 21 65535 1]Yep, our group's gotten bigger.[n][w][e]
[s]Now that Teddie's on the front lines,[n]I need to do my best too.[n][w][e]

[msg KANJI_RA_1 [Kanji]]
[s][bup 6 11 65535 1]I love having that fuzzball around![n]So soft... so fuzzy![n][w][e]
[s]It's like, it makes me twice as psyched![n][w][e]

[msg RISE_RA_1 [Rise]]
[s]Now it's my turn to help you guys[n]out, Senpai![n][w][e]
[s]Don't worry, just leave it to me![n][w][e]

[msg KUMA_RA_1 [Teddie]]
[s][bup 8 1 0 1]Rise-chan's definitely talented![n]I can relax and leave the rest to her...[n][w][e]
[s][bup 8 3 0 1]I'm gonna go full throttle! I've got[n]your back, Senpai![n][w][e]

[msg YOSUKE_RA_2 [Yosuke]]
[s][bup 2 10 65535 1]The police are already on the move...[n]Weird.[n][w][e]
[s]It's just not registering with me...[n]Was what he was saying for reals?[n][w][e]

[msg CHIE_RA_2 [Chie]]
[s][bup 3 13 65535 1]Could there be... no more reason for[n]us to come here anymore?[n][w][e]
[s]It feels like something's missing...[n][w][e]

[msg YUKIKO_RA_2 [Yukiko]]
[s][bup 4 20 65535 1]It'd be better if the case really had[n]come to an end...[n][w][e]
[s][bup 4 23 65535 1]But has it, though?[n][w][e]

[msg KANJI_RA_2 [Kanji]]
[s][bup 6 10 65535 1]......[n][w][e]
[s][bup 6 14 65535 1]......![n][w][e]
[s]Th-That ain't it! I wasn't thinking[n]about that kid![n][w][e]

[msg RISE_RA_2 [Rise]]
[s]Something just doesn't fit...[n][w][e]
[s]What that boy said was true, but...[n][w][e]

[msg KUMA_RA_2 [Teddie]]
[s][bup 8 1 0 1]If the culprit's caught, will it become[n]peaceful here again? I hope he gets[n]arrested soon.[n][w][e]
[s][bup 8 1 0 1]...But you guys look sad. Are you okay?[n][w][e]

[msg YOSUKE_RA_3 [Yosuke]]
[s][bup 2 13 65535 1]......[n][w][e]
[s]My midterm results were bad, so my[n]parents are riding me about it...[n][w][e]
[s][fName]... I don't wanna go home today...[n][w][e]

[msg CHIE_RA_3 [Chie]]
[s][bup 3 14 65535 1]Oh... I forgot my English textbook.[n][w][e]
[s][bup 3 13 65535 1]......[n][w][e]
[s]Well, it's not like I was going to[n]study it or anything...[n][w][e]

[msg YUKIKO_RA_3 [Yukiko]]
[s][bup 4 20 65535 1]Finals are already coming up... But we[n]just had our midterms not long ago.[n][w][e]
[s]Ever since we started coming here to[n]explore, the time seems to vanish...[n][w][e]

[msg KANJI_RA_3 [Kanji]]
[s][bup 6 11 65535 1]It's great that we get to go home early[n]before exams.[n][w][e]
[s][bup 6 10 65535 1]Huh? Studying?[n][w][e]
[s]Who cares about that stuff? I'm still[n]a first-year...[n][w][e]

[msg RISE_RA_3 [Rise]]
[s]Exams, huh...? It's been a while since[n]I had to worry about those.[n][w][e]
[s]Well, I'll be okay, right?[n][w][e]

[msg KUMA_RA_3 [Teddie]]
[s][bup 8 1 0 1]Exams... That's the second time I've[n]heard that term.[n][w][e]
[s][bup 8 4 0 1]Teddie the Outcast Returns...[n][w][e]

[msg YOSUKE_RA_4 [Yosuke]]
[s][bup 2 11 65535 1]I think I did pretty well this time![n]You know, I can really step up when[n]I want to.[n][w][e]
[s]Now there's nothing holding me back[n]from exploring this place![n][w][e]

[msg CHIE_RA_4 [Chie]]
[s][bup 3 12 65535 1]Some things are just more important than[n]studying. Th-That's why it's okay...[n][w][e]
[s][bup 3 13 65535 1]......[n][w][e]
[s]*siiiiiiigh*[n][w][e]

[msg YUKIKO_RA_4 [Yukiko]]
[s][bup 4 21 65535 1]I'm done checking over the answers...[n]I think I did okay this time too.[n][w][e]
[s]Summer vacation will be starting soon,[n]so that'll make searching through here[n]much easier.[n][w][e]

[msg KANJI_RA_4 [Kanji]]
[s][bup 6 13 65535 1]...Yo, Senpai.[n][w][e]
[s]If you see my mom, can you tell her we[n]didn't have exams this year...?[n][w][e]
[s]...Yeah, I figured it wouldn't work...[n][w][e]

[msg RISE_RA_4 [Rise]]
[s]Did you hear, Senpai!? I can't believe[n]they're making me take remedial lessons![n][w][e]
[s]I don't time for that stuff![n][w][e]

[msg KUMA_RA_4 [Teddie]]
[s][bup 8 1 0 1]It seems like these exam thingies were[n]pretty tough.[n][w][e]
[s]How did you do, Sensei?[n][w][e]

[msg YOSUKE_MA_1 [Yosuke]]
[s][bup 2 11 65535 1]It feels like we're enjoying everything[n]summer has to offer, huh?[n][w][e]
[s]The crowds at Junes have calmed down,[n]so I won't call you up out of nowhere[n]to help out anymore.[n][w][e]
[s][bup 2 10 65535 1]Though then again, if anything happens,[n]I might have to ask for your help again.[n][w][e]

[msg YOSUKE_MA_1a [Yosuke]]
[s][bup 2 13 65535 1]*sigh*[n][w][e]
[s]I know you sent through hell with[n]remedial lessons, but it was hell[n]at Junes, too...[n][w][e]
[s][bup 2 14 65535 1]Seriously, too many customers![n]Too few part-timers![n][w][e]
[s][bup 2 13 65535 1]I've never been so thankful before to[n]have Teddie around...[n][w][e]

[msg CHIE_MA_1 [Chie]]
[s][bup 3 10 65535 1]The festival's over, and summer vacation[n]keeps on going...[n][w][e]
[s][bup 3 13 65535 1]*siiiiigh*[n]My wallet feels light, too...[n][w][e]
[s]How come the stuff they sell at[n]festivals has to be so expensive?[n][w][e]

[msg CHIE_MA_1a [Chie]]
[s][bup 3 11 65535 1]You had to go through remedial lessons?[n][w][e]
[s]Well, summer's just gotten started,[n]so from here on out it's nothing[n]but fun![n][w][e]

[msg YUKIKO_MA_1 [Yukiko]]
[s][bup 4 21 65535 1]It's busy every year around this time...[n]but somehow, it's fun this year.[n][w][e]
[s]I was actually able to go to the[n]festival hang out with everyone![n][w][e]
[s][bup 4 20 65535 1]It's too bad that I couldn't work[n]part-time with Chie, though...[n][w][e]
[s][bup 4 21 65535 1]You went too, right [fName]-kun?[n][w][e]

[msg YUKIKO_MA_1a [Yukiko]]
[s][bup 4 21 65535 1]It's busy every year around this time...[n]but somehow, it's fun this year.[n][w][e]
[s]I was actually able to go to the[n]festival hang out with everyone![n][w][e]
[s][bup 4 20 65535 1]It's too bad that I couldn't work[n]part-time with Chie, though...[n][w][e]
[s][bup 4 24 65535 1]Oh, but I guess you couldn't either,[n]huh [fName]-kun?[n][w][e]
[s][bup 4 21 65535 1]Congratulations for getting through[n]remedial lessons.[n][w][e]

[msg KANJI_MA_1 [Kanji]]
[s][bup 6 11 65535 1]I'm free at last! Those remedial[n]lessons took so frickin' long...[n][w][e]
[s]But it's playtime now! Let's put all[n]that shit behind us![n][w][e]

[msg KANJI_MA_1a [Kanji]]
[s][bup 6 11 65535 1]I'm free at last! Those remedial[n]lessons took so frickin' long...[n][w][e]
[s]*sniff* You're like my war buddy,[n]Senpai.[n][w][e]

[msg RISE_MA_1 [Rise]]
[s]Mmmm, it feels great to be free![n][w][e]
[s]I'm not gonna let this sudden work ruin[n]my break! I'm gonna give it my all and[n]have fun![n][w][e]
[s]...Even more so since the first half[n]was ruined...[n][w][e]

[msg RISE_MA_1a [Rise]]
[s]Mmmm, it feels great to be free![n][w][e]
[s]I'm not gonna let this sudden work ruin[n]my break! I'm gonna give it my all and[n]have fun![n][w][e]
[s]The first half kinda sucked, but that[n]went for you too, huh Senpai? Let's take[n]back what's rightfully ours![n][w][e]

[msg KUMA_MA_1 [Teddie]]
[s][bup 8 1 0 1]Teddie, the dependable super-employee[n]of Junes! One step at a time, I'm slowly[n]closing in on that title...[n][w][e]
[s]You saw how hard I worked, right Sensei!?[n][w][e]
[s]Bring Nana-chan next time and come see![n][w][e]

[msg KUMA_MA_1a [Teddie]]
[s][bup 8 1 0 1]Teddie, the dependable super-employee[n]of Junes! One step at a time, I'm slowly[n]closing in on that title...[n][w][e]
[s]Come see how hard I'm working, Sensei![n][w][e]
[s]Don't forget to bring Nana-chan along![n][w][e]

[msg YOSUKE_MA_2 [Yosuke]]
[s][bup 2 10 65535 1]It just hit me after watching Nanako-[n]chan, but we had homework too, huh...?[n][w][e]
[s][bup 2 15 65535 1]Ugh, what a pain...[n][w][e]

[msg CHIE_MA_2 [Chie]]
[s][bup 3 13 65535 1]Homework...[n][w][e]
[s]*siiiiiigh* There's definitely going to[n]be a pop quiz after vacation ends, too.[n][w][e]
[s]It's at times like these that I really[n]envy Yukiko...[n][w][e]

[msg YUKIKO_MA_2 [Yukiko]]
[s][bup 4 21 65535 1]Do you think Nanako-chan will get all[n]her homework done?[n][w][e]
[s]*chuckle* With her big brother helping[n]her out, I'm sure she'll be all right.[n][w][e]

[msg KANJI_MA_2 [Kanji]]
[s][bup 6 10 65535 1]......[n][w][e]
[s]I feel like I'm forgetting something[n]important...[n][w][e]
[s]Wonder what it is...?[n][w][e]
[s][bup 6 11 65535 1]...Well, I guess it can't be that[n]important, right?[n][w][e]

[msg RISE_MA_2 [Rise]]
[s]Special homework for people who had to[n]take remedial lessons...[n][w][e]
[s]*sigh* I want you to help me with[n]my homework too, Senpai.[n][w][e]
[s]I guess I'll get Kanji to show me[n]his later.[n][w][e]

[msg KUMA_MA_2 [Teddie]]
[s][bup 8 1 0 1]Nana-chan, Yosuke, Sensei... everyone's[n]doing homework...[n][w][e]
[s]I felt lonely and a little mad,[n]so I tried doing homework too.[n][w][e]
[s][bup 8 4 0 1]...It made me even lonelier...[n][w][e]

[msg YOSUKE_MA_3 [Yosuke]]
[s][bup 2 10 65535 1]Geez, first the campout and now this...[n]Our school has some seriously lame events.[n][w][e]
[s]Well, since the usual gang is coming[n]along, at least we won't get bored.[n][w][e]
[s][bup 2 14 65535 1]Oh, that's right! We need to remember[n]to get a souvenir for Teddie, too.[n][w][e]

[msg CHIE_MA_3 [Chie]]
[s][bup 3 11 65535 1]Even though the case is closed, we keep[n]coming here...[n][w][e]
[s]I know I won't be able to move around[n]much during the school trip, so I might[n]as well do it now![n][w][e]

[msg YUKIKO_MA_3 [Yukiko]]
[s][bup 4 20 65535 1]I'm actually looking forward to going[n]to Port Island.[n][w][e]
[s]I rarely leave Inaba... Plus...[n][w][e]
[s][bup 4 21 65535 1]I'm sure it'll be lots of fun with[n]everyone else going too![n][w][e]

[msg KANJI_MA_3 [Kanji]]
[s][bup 6 10 65535 1]Oh man, I'm getting kinda nervous.[n][w][e]
[s]I gotta check the trip guide one more[n]time when I get back, and double-check[n]my luggage, too...[n][w][e]
[s]You all set, [fName]-senpai?[n][w][e]

[msg RISE_MA_3 [Rise]]
[s]*chuckle* It's been a while since I've[n]gone on a trip other than shooting on[n]location![n][w][e]
[s]Oh, hey Senpai! Let's go somewhere[n]together during our free time![n][w][e]

[msg KUMA_MA_3 [Teddie]]
[s][bup 8 1 0 1]Port Island, huh? You guys are going[n]pretty far away from here...[n][w][e]
[s]How many bananas are you allowed[n]to bring?[n][w][e]

[msg YOSUKE_MA_4 [Yosuke]]
[s][bup 2 11 65535 1]Did Nanako-chan like the souvenir you[n]bought her?[n][w][e]
[s]Didn't she miss you? You were gone for[n]three days...[n][w][e]
[s]I know the part-time girls at Junes[n]were freaking out with Teddie gone.[n][w][e]

[msg CHIE_MA_4 [Chie]]
[s][bup 3 13 65535 1]*sigh* The city's so great...[n][w][e]
[s]I like the restaurants here too,[n]but that ramen... That soup that was[n]so different from Aiya's...[n][w][e]
[s]*siiiiigh*[n][w][e]

[msg YUKIKO_MA_4 [Yukiko]]
[s][bup 4 20 65535 1]The other schools have very interesting[n]teachers, it seems.[n][w][e]
[s]I'm talking about the one who gave us[n]our lecture, of course, but...[n][w][e]
[s][bup 4 24 65535 1]...Did you see the teacher who was[n]wearing a samurai helm?[n][w][e]

[msg KANJI_MA_4 [Kanji]]
[s][bup 6 10 65535 1]The trip was fun, but it's good to be[n]back home.[n][w][e]
[s]All the buildings there were so damn[n]huge, I felt tiny next to 'em.[n][w][e]
[s]...Is that weird?[n][w][e]

[msg RISE_MA_4 [Rise]]
[s]Awww, it went by too fast. There were[n]so many other places I wanted to check[n]out with you guys.[n][w][e]
[s]Hey, Senpai, if we ever get another[n]chance, let's go again, okay?[n][w][e]
[s]Of course, next time'll be just the two[n]of us...[n][w][e]
[s]Heehee, just kidding.[n][w][e]

[msg KUMA_MA_4 [Teddie]]
[s][bup 8 1 0 1]I had so many new experiences...[n]I'm glad I had the guts to go through[n]with it.[n][w][e]
[s]The world over there is so big![n]I was seriously impressed.[n][w][e]

[msg YOSUKE_MA_5 [Yosuke]]
[s][bup 2 10 65535 1]...Something's bothering me.[n][w][e]
[s][bup 2 13 65535 1]Did Naoto seem like the type of guy[n]to say things like that? I mean...[n]He seemed different from usual...[n][w][e]

[msg CHIE_MA_5 [Chie]]
[s][bup 3 13 65535 1]It seems a little off to me...[n][w][e]
[s]Urgh... Maybe there's no use worrying[n]about it, but he did seem a little[n]strange...[n][w][e]
[s]Though I doubt someone as careful as[n]Naoto-kun would do anything dumb...[n][w][e]

[msg YUKIKO_MA_5 [Yukiko]]
[s][bup 4 23 65535 1]The case is over... right?[n][w][e]
[s]Somehow... I feel uneasy about it.[n][w][e]
[s]I hope it's just my imagination.[n][w][e]

[msg KANJI_MA_5 [Kanji]]
[s][bup 6 10 65535 1]I know something's up, but I just[n]can't put it all together...[n][w][e]
[s]Dammit, this is pissing me off...[n][w][e]

[msg RISE_MA_5 [Rise]]
[s]I know better than anyone that you guys[n]don't treat this as a game.[n][w][e]
[s]That's not why you rescued me...[n][w][e]
[s]And still, that kid...[n][w][e]

[msg KUMA_MA_5 [Teddie]]
[s][bup 8 1 0 1]I heard about what happened. It's about[n]that boy I saw during the trip, right?[n][w][e]
[s]I have a feeling that he's planning[n]something... He didn't seem like an[n]ordinary kid.[n][w][e]
[s]I mean, he's right behind me in the[n]pretty boy rankings...[n][w][e]

[msg YOSUKE_NA_1 [Yosuke]]
[s][bup 2 11 65535 1]To be honest, I'm really glad she's with[n]us now. The more allies, the better![n][w][e]
[s]Alright! Let's get cracking and solve[n]this case ourselves![n][w][e]

[msg CHIE_NA_1 [Chie]]
[s][bup 3 14 65535 1]Just one surprise after another...[n][w][e]
[s]First the case turned out to not really[n]be closed, and then Naoto-kun...[n][w][e]
[s]Now that the secret's out, it makes[n]sense, but I'd never have guessed in[n]a million years...[n][w][e]

[msg YUKIKO_NA_1 [Yukiko]]
[s][bup 4 20 65535 1]The form that Personas take really do[n]differ from person to person.[n][w][e]
[s]I was surprised when I saw Naoto-kun's.[n]...It's kind of cute, isn't it?[n][w][e]

[msg KANJI_NA_1 [Kanji]]
[s][bup 6 10 65535 1]......[n][w][e]
[s][bup 6 14 65535 1]......![n][w][e]
[s]Wh-What!? I ain't daydreaming![n][w][e]
[s][bup 6 12 65535 1]What did you think I was thinking[n]abou--I mean, I'm not thinking[n]about anything, dammit![n][w][e]

[msg RISE_NA_1 [Rise]]
[s]......[n][w][e]
[s]You know, I've been thinking ever since[n]you guys rescued me...[n][w][e]
[s]But it's an amazing thing to be able[n]save people like this.[n][w][e]
[s]You guys rule, Senpai![n][w][e]

[msg KUMA_NA_1 [Teddie]]
[s][bup 8 2 0 1]Heehee, more girls are always welcome[n]in our group![n][w][e]
[s]Wow, she's a beaut. She brings that[n]flowery touch a group like ours needs![n][w][e]

[msg NAOTO_NA_1 [Naoto]]
[s][bup 7 10 65535 1]I'm not yet accustomed to this power,[n]but I feel as though I know about it[n]already...[n][w][e]
[s]At this rate, I believe it won't be long[n]before I become adept with it.[n][w][e]
[s]Would you mind going in a tad deeper?[n]I want to practice this power further...[n][w][e]

[msg YOSUKE_NA_2 [Yosuke]]
[s][bup 2 13 65535 1]It feels like... time's going by real[n]quick this year...[n][w][e]
[s]Didn't we have exams just the other day?[n]Is it just my imagination?[n][w][e]
[s][bup 2 12 65535 1]Argh, dammit! How am I supposed to[n]remember all these historical dates!?[n][w][e]

[msg CHIE_NA_2 [Chie]]
[s][bup 3 12 65535 1]This time... I'm gonna ace 'em.[n][w][e]
[s]I already had Yukiko show me all her[n]notes, and I kept all the handouts[n]from class![n][w][e]
[s]Th-This time I'll survive for sure![n][w][e]

[msg YUKIKO_NA_2 [Yukiko]]
[s][bup 4 23 65535 1]We have no idea who the culprit may be...[n]I wonder why they're doing all this..[n][w][e]
[s]Lately, I've been thinking about things[n]like that.[n][w][e]
[s]I know that no matter how much I think,[n]I won't reach an answer, but still...[n][w][e]

[msg KANJI_NA_2 [Kanji]]
[s][bup 6 10 65535 1]Huh? Studying? Haven't even started.[n][w][e]
[s]Actually, what were we covering in class[n]now? Infinitives...? Something like that.[n][w][e]
[s]Well, it's a multiple-choice test...[n]Guessing's easier than studying.[n][w][e]

[msg RISE_NA_2 [Rise]]
[s]Ugh... It's that time again...[n][w][e]
[s]Geez, there's no need for us to study[n]so much, is there!?[n][w][e]
[s]English... I hate English...[n][w][e]
[s]Senpai, will you tutor me sometime?[n][w][e]

[msg KUMA_NA_2 [Teddie]]
[s][bup 8 4 0 1]So it's that time of year again...[n]I'm always left out when you guys start[n]talking about exams.[n][w][e]
[s]Hmph, that's fine with me. I'll just[n]work at Junes. I wonder if Nana-chan[n]will come by to play...[n][w][e]

[msg NAOTO_NA_2 [Naoto]]
[s][bup 7 10 65535 1]That reminds me, exams are coming[n]up soon.[n][w][e]
[s][bup 7 11 65535 1]This is my first exam at this school,[n]so I'm somewhat looking forward to it.[n][w][e]
[s]Since all the teachers are unique,[n]I can't predict what kinds of problems[n]they'll present us with.[n][w][e]

[msg YOSUKE_NA_3 [Yosuke]]
[s][bup 2 13 65535 1]Uuuugh... Now isn't the time for this...[n][w][e]
[s][bup 2 14 65535 1]No, that's not true, right?[n]We gotta find the killer![n][w][e]
[s][bup 2 13 65535 1]......[n][w][e]
[s]I'm gonna have to pull an all-nighter[n]once I get back...[n][w][e]

[msg CHIE_NA_3 [Chie]]
[s][bup 3 13 65535 1]......[n][w][e]
[s]...I know this is important, sure...[n]But...[n][w][e]
[s]Aaaargh... Was this really the right[n]choice...? It really looks like I'm[n]dodging my exams...[n][w][e]
[s]Dear God, oh Buddha, please forgive me...[n][w][e]

[msg YUKIKO_NA_3 [Yukiko]]
[s][bup 4 21 65535 1]Mmmm... This is actually pretty[n]refreshing.[n][w][e]
[s]It's no use staying at home all day...[n]So now's my time to get as strong[n]as I can.[n][w][e]
[s]Doesn't that go for you too,[n][fName]-kun?[n][w][e]

[msg KANJI_NA_3 [Kanji]]
[s][bup 6 10 65535 1]Bwuh? What's up?[n][w][e]
[s][bup 6 14 65535 1]Shouldn't I be studying? Hey, you're the[n]one who asked me to come here, Senpai![n][w][e]
[s][bup 6 10 65535 1]Not that I care. I already threw in the[n]towel on exams... back in summer.[n][w][e]

[msg RISE_NA_3 [Rise]]
[s]This is much more important right now[n]than studying![n][w][e]
[s]It's something that only I can do...[n][w][e]
[s]...Huh? Chie-senpai was saying the[n]same thing?[n][w][e]
[s]...Maybe I am doomed...[n][w][e]

[msg KUMA_NA_3 [Teddie]]
[s][bup 8 4 0 1]Urrgh, exams... Maaaan, if only we[n]didn't have to put up with these...[n][w][e]
[s][bup 8 1 0 1]That was my Yosuke impression.[n]Did it sound like him?[n][w][e]

[msg NAOTO_NA_3 [Naoto]]
[s][bup 7 10 65535 1]Is everyone all right?[n][w][e]
[s]Solving the case is important, of course,[n]so I don't object to being here...[n][w][e]
[s][bup 7 13 65535 1]But they'd better not cry about it later.[n][w][e]

[msg YOSUKE_NA_4 [Yosuke]]
[s][bup 2 15 65535 1]All I gotta do is pull an all-nighter![n]...Easier said than done, though.[n][w][e]
[s][bup 2 13 65535 1]*sigh*[n][w][e]
[s]Don't ask anymore, [fName].[n][w][e]

[msg CHIE_NA_4 [Chie]]
[s][bup 3 11 65535 1]When I went over the test questions[n]after I was done, I think I actually[n]did pretty well.[n][w][e]
[s]I'm not gonna let Yosuke say whatever[n]he wants anymore![n][w][e]
[s]Now, let's get back to the search![n][w][e]

[msg YUKIKO_NA_4 [Yukiko]]
[s][bup 4 23 65535 1]Chie seemed to do well this time...[n]I, on the other hand, wasn't so sure.[n][w][e]
[s]Some things about the case and such[n]were bothering me while I was taking[n]the exams.[n][w][e]
[s]...I really should stop obsessing over[n]it so much.[n][w][e]

[msg KANJI_NA_4 [Kanji]]
[s][bup 6 13 65535 1]...It wasn't such a great idea to check[n]my answers against the others...[n][w][e]
[s]Where'd that kid learn all this stuff?[n][w][e]

[msg RISE_NA_4 [Rise]]
[s]There really isn't anything going on[n]today, so this trip is kinda relaxing.[n][w][e]
[s]You want to talk a bit? Sure, but...[n][w][e]
[s]Discussing the exams is positively[n]forbidden.[n][w][e]
[s]*siiiiigh*[n][w][e]

[msg KUMA_NA_4 [Teddie]]
[s][bup 8 2 0 1]The girls will finally come back to[n]Junes now! I'm one happy bear![n][w][e]
[s]I was getting tired of the slow period[n]during your examinations.[n][w][e]

[msg NAOTO_NA_4 [Naoto]]
[s][bup 7 10 65535 1][fName]-san...[n][w][e]
[s]I know I'm in no position to say this,[n]but I think you should help out the[n]other two first-years.[n][w][e]
[s][bup 7 13 65535 1]Studies aren't everything in life, but...[n]Even so...[n][w][e]

[msg YOSUKE_NA_5 [Yosuke]]
[s][bup 2 11 65535 1]Man, this is a fun year so far! And it[n]looks like the Culture Festival's going[n]to be just as awesome![n][w][e]
[s]...But I didn't think the group date[n]cafe would go through.[n][w][e]
[s]Well, I'm sure it'll work out in the end.[n][w][e]

[msg CHIE_NA_5 [Chie]]
[s][bup 3 13 65535 1]*siiigh*[n][w][e]
[s]Does Yosuke ever do anything useful...?[n][w][e]
[s][bup 3 12 65535 1]A group date at a school? Sheesh...[n][w][e]
[s][bup 3 11 65535 1]Well, we'll just have to pray that it'll[n]end without any problems.[n][w][e]

[msg YUKIKO_NA_5 [Yukiko]]
[s][bup 4 21 65535 1]*chuckle* I'm looking forward to the[n]Culture Festival too.[n][w][e]
[s]All the school events have been fun ever[n]since you came here, [fName]-kun.[n][w][e]
[s][bup 4 20 65535 1]...But I'm still wondering what one does[n]at a group date cafe.[n][w][e]

[msg KANJI_NA_5 [Kanji]]
[s][bup 6 11 65535 1]Everyone in your class is gonna do[n]something, right?[n][w][e]
[s]Whoa, whoa! No need to tell me what you[n]guys have planned![n][w][e]
[s]Heheh... I prefer to be surprised.[n]I'll be looking forward to it when[n]the festival starts![n][w][e]

[msg RISE_NA_5 [Rise]]
[s]Heehee, now that the tests are over,[n]up next is the Culture Festival![n][w][e]
[s]I've only been able to take part as[n]a guest up till now, so I've always[n]wanted to actually walk around in one.[n][w][e]
[s]Hey, Senpai... I wasn't joking when[n]I said I'd keep myself free for you[n]on that day, okay?[n][w][e]

[msg KUMA_NA_5 [Teddie]]
[s][bup 8 1 0 1]Other people can go to the Culture[n]Festival too!?[n][w][e]
[s]Mwahahahaha... My hour at last![n][w][e]

[msg NAOTO_NA_5 [Naoto]]
[s][bup 7 14 65535 1]The Culture Festival...[n][w][e]
[s]I'm not entirely comfortable with[n]such events, but...[n][w][e]
[s][bup 7 11 65535 1]Everyone else seems to be looking[n]forward to it.[n][w][e]

[msg YOSUKE_NA_6 [Yosuke]]
[s][bup 2 13 65535 1]Photos are showing up everywhere...[n][w][e]
[s][bup 2 12 65535 1]Dammit... How did this happen!?[n][w][e]
[s]I mean, who took them!? If they're[n]going around, does that mean there's[n]a demand for them!? Who wants them!?[n][w][e]

[msg CHIE_NA_6 [Chie]]
[s][bup 3 13 65535 1]......[n][w][e]
[s]H-Hey. I could tell those things hit[n]you pretty hard... Are you okay?[n][w][e]
[s][bup 3 11 65535 1]Oh no, yeah, that's fine if you were[n]all right... Ahahahaha.[n][w][e]
[s][speaker] [n]> Chie's laugh sounds somewhat dry...[n][w][e]

[msg YUKIKO_NA_6 [Yukiko]]
[s][bup 4 23 65535 1]I'm a little disappointed that Teddie[n]walked away with the trophy.[n][w][e]
[s]I thought you were quite pretty when I[n]finished with you, [fName]-kun...[n][w][e]

[msg KANJI_NA_6 [Kanji]]
[s][bup 6 13 65535 1]I dunno how to put it, but... It was[n]Hell in so many ways...[n][w][e]
[s]Uurgh, that feeling...[n][w][e]

[msg RISE_NA_6 [Rise]]
[s]Ahhh, that was so much fun! I had as[n]good a time as a girl could want![n][w][e]
[s]*chuckle* Kanji was pretty mad, but it's[n]all in fun, right?[n][w][e]
[s]Oh, and you were really cute too, Senpai![n][w][e]

[msg KUMA_NA_6 [Teddie]]
[s][bup 8 1 0 1]It was kinda depressing at the end,[n]but I still had a lot of fun![n][w][e]
[s]School is a fun place![n][w][e]

[msg NAOTO_NA_6 [Naoto]]
[s][bup 7 13 65535 1]I can't believe it turned out the[n]way it did... There were so many[n]unpredictable factors...[n][w][e]
[s][bup 7 11 65535 1]But sometimes... chaos can be good.[n][w][e]
[s][bup 7 14 65535 1]I-I won't say that it was in this[n]case, however.[n][w][e]

[msg YOSUKE_NAM_1 [Yosuke]]
[s][bup 2 13 65535 1]Doesn't something seem wrong?[n][w][e]
[s]You know... The sun hasn't been out[n]at all lately...[n][w][e]
[s]We caught the killer, but something[n]doesn't feel right...[n][w][e]

[msg CHIE_NAM_1 [Chie]]
[s][bup 3 13 65535 1]My mom's been complaining that she still[n]can't hang the laundry out to dry...[n][w][e]
[s]It's been weird lately. Something feels[n]wrong... I don't like it.[n][w][e]
[s]*sigh* If this keeps up, my English[n]grade will be in the toilet again...[n][w][e]

[msg YUKIKO_NAM_1 [Yukiko]]
[s][bup 4 23 65535 1]Isn't... something wrong?[n]I can't really describe what...[n][w][e]
[s]It's like... that feeling I used to get[n]right before the fog appeared never[n]goes away anymore...[n][w][e]

[msg KANJI_NAM_1 [Kanji]]
[s][bup 6 10 65535 1]Stay here, go back home... Either way,[n]the fog's still around...[n][w][e]
[s]Something doesn't feel right.[n][w][e]
[s]Nanako-chan hasn't come back from that[n]hospital either...[n][w][e]

[msg RISE_NAM_1 [Rise]]
[s]Every single time I check the weather[n]report, it's always foggy.[n]This definitely isn't normal...[n][w][e]

[msg KUMA_NAM_1 [Teddie]]
[s][bup 8 4 0 1]Something's not right lately...[n][w][e]
[s]...Sometimes I can't tell where I am...[n][w][e]
[s]Am I in this world or that one...[n][w][e]
[s]...I wanna see Nana-chan.[n][w][e]

[msg NAOTO_NAM_1 [Naoto]]
[s][bup 7 10 65535 1]There's been no progress on Namatame's[n]interrogation, and Nanako-chan's[n]condition hasn't changed either...[n][w][e]
[s][bup 7 13 65535 1]It's rather irritating. And just as we[n]finally caught the culprit...[n][w][e]

[msg YOSUKE_CLUB [Yosuke]]
[s][bup 2 10 65535 1]Oh yeah, aren't you going to join[n]any clubs?[n][w][e]
[s]Wasn't there one that's still looking[n]for members?[n][w][e]

[msg CHIE_CLUB [Chie]]
[s][bup 3 10 65535 1]Hey, aren't you going to join any clubs,[n][fName]-kun?[n][w][e]
[s][bup 3 11 65535 1]I'm totally sure you'd have a lot to[n]offer them, too![n][w][e]
[s]The transfer student from the big city[n]makes his brilliant debut![n][w][e]
[s]Hehe... just messin' with you.[n][w][e]

[msg YUKIKO_CLUB [Yukiko]]
[s][bup 4 20 65535 1][fName]-kun, aren't you in[n]any clubs?[n][w][e]
[s]I want to join one too, but I have to[n]help my family...[n][w][e]

[msg KANJI_CLUB [Kanji]]
[s][bup 6 10 65535 1]You ain't in any clubs, Senpai?[n][w][e]
[s][bup 6 11 65535 1]Then that makes two of us. I ain't good[n]at doing stuff in a group with everyone.[n][w][e]

[msg YOSUKE_CLUB_1 [Yosuke]]
[s][bup 2 10 65535 1]Kou and Daisuke get along really well.[n]But they're in different clubs right?[n][w][e]
[s]Man, they should just be in the same[n]club together. Don't you think?[n][w][e]
[s][bup 2 11 65535 1]If you joined in, and all three of you[n]were in the same club, that would make[n]one hell of a team![n][w][e]

[msg CHIE_CLUB_1 [Chie]]
[s][bup 3 11 65535 1]Daisuke-kun and Kou-kun get along really[n]well. Maybe they're on the same page,[n]since they're both into sports?[n][w][e]
[s]I won't let those guys get ahead of me![n]I'm gonna work harder at my club too![n][w][e]

[msg YUKIKO_CLUB_1 [Yukiko]]
[s][bup 4 21 65535 1]A sports club... That sounds so cool.[n][w][e]
[s]People in the sports clubs all seem to[n]get along. Is it the same for you too,[n][fName]-kun?[n][w][e]

[msg KANJI_CLUB_1 [Kanji]]
[s][bup 6 10 65535 1]I saw you running out on the track the[n]other day, Senpai.[n][w][e]
[s][bup 6 11 65535 1]You know... it actually looked like[n]a lot of fun. I wonder if I should join[n]one too...[n][w][e]

[msg YOSUKE_CLUB_2 [Yosuke]]
[s][bup 2 10 65535 1]There's a girl who comes to our class[n]sometimes... is she from your club?[n][w][e]
[s]Ahhh, that's right... Cultural clubs are[n]where all the girls hang out.[n][w][e]
[s][bup 2 11 65535 1]Hey, you better give me every detail[n]of who you're after next time![n][w][e]

[msg CHIE_CLUB_2 [Chie]]
[s][bup 3 10 65535 1]A cultural club, huh...? I never even[n]thought about joining one.[n][w][e]
[s]I don't think I'd be able to juggle[n]multiple clubs, though, and I don't[n]want to quit the one I'm in now.[n][w][e]

[msg YUKIKO_CLUB_2 [Yukiko]]
[s][bup 4 21 65535 1]I sometimes see a girl from another[n]class come to see you, but is she[n]from your club?[n][w][e]
[s]Hmmm... that's cool. I don't have any[n]friends from other classes...[n][w][e]
[s]I wish I could start taking part in[n]clubs too, but...[n][w][e]

[msg KANJI_CLUB_2 [Kanji]]
[s][bup 6 10 65535 1]Wow, you're in a cultural club? There's[n]this one I actually wanna join, but...[n][w][e]
[s][bup 6 13 65535 1]...Well, it seemed like they might turn[n]me down, so I ended up passing on it.[n][w][e]

[msg YOSUKE_BYTE_1 [Yosuke]]
[s][bup 2 10 65535 1]Did you see the bulletin board in the[n]shopping district? Wouldn't taking care[n]of kids be right up your alley?[n][w][e]
[s][bup 2 11 65535 1]You know how they say that raising kids[n]is a constant battle. Just like Shadows![n][w][e]
[s]Why don't you try applying for it?[n][w][e]
[s][bup 2 10 65535 1]Oh, I'll pass, though.[n][w][e]

[msg CHIE_BYTE_1 [Chie]]
[s][bup 3 10 65535 1]Did you see the bulletin board in the[n]shopping district?[n][w][e]
[s]There was a part-time job listed for[n]a day care center. Dealing with kids,[n]huh...?[n][w][e]
[s]...I have a feeling I'd just play with[n]them, and it wouldn't be work at all.[n][w][e]
[s]Oh, but you'd be cut out for it,[n]right [fName]-kun? I mean, you are[n]our leader after all![n][w][e]

[msg YUKIKO_BYTE_1 [Yukiko]]
[s][bup 4 20 65535 1]I heard that the day care center is[n]looking for a part-time worker...[n][w][e]
[s]You would be dealing not only with the[n]children, but their parents too, so I[n]could see it being pretty stressful.[n][w][e]
[s]The network that mothers form with one[n]another is insane. You'd have to mind[n]your every move.[n][w][e]

[msg KANJI_BYTE_1 [Kanji]]
[s][bup 6 10 65535 1]I hear that the day care center's[n]looking for part-timers. I ain't[n]interested, though.[n][w][e]
[s][bup 6 11 65535 1]But you're good with kids, Senpai.[n]Maybe it'd work out for you.[n][w][e]

[msg YOSUKE_BYTE_2 [Yosuke]]
[s][bup 2 10 65535 1]You know Inaba Municipal Hospital?[n]I hear they're looking for part-time[n]workers.[n][w][e]
[s][bup 2 11 65535 1]It's the perfect chance to get acquainted[n]with some fine-lookin' nurses![n][w][e]
[s][bup 2 10 65535 1]...Or so I thought, but I hear the[n]work there's really tough.[n][w][e]

[msg CHIE_BYTE_2 [Chie]]
[s][bup 3 10 65535 1]Cleaning part-time at a hospital...[n][w][e]
[s]The pay's good and I think it'd be good[n]for me, since it takes strength, but...[n][w][e]
[s][bup 3 12 65535 1]B-Being in a hospital at night!?[n]What if something appeared--[n][w][e]
[s][bup 3 13 65535 1]...L-Let's not talk about it. I hear[n]that only attracts them...[n][w][e]

[msg YUKIKO_BYTE_2 [Yukiko]]
[s][bup 4 20 65535 1]Did you see the bulletin board in the[n]shopping district?[n][w][e]
[s]I hear that there's a part-time job[n]available to clean the hospital. Though[n]I thought a janitor service did that...[n][w][e]
[s]But it sounds pretty tough. It's late[n]at night, and you'd have to be careful[n]about what you do.[n][w][e]
[s][bup 4 21 65535 1]I think you'd be able to do it with no[n]problems, though. Why not schedule an[n]interview, [fName]-kun?[n][w][e]

[msg KANJI_BYTE_2 [Kanji]]
[s][bup 6 10 65535 1]The part-time job cleaning at the[n]hospital... You saw that post too,[n]Senpai?[n][w][e]
[s][bup 6 12 65535 1]I'm gonna warn you as a friend.[n]You better not do it.[n][w][e]
[s]It wears you out, and on top of that...[n][w][e]
[s]......[n][w][e]
[s][bup 6 10 65535 1]Well, I guess a guy like you...[n]Yeah, you might be okay, Senpai.[n][w][e]

[msg YOSUKE_BYTE_3 [Yosuke]]
[s][bup 2 10 65535 1]Part-time job as a tutor, huh...?[n][w][e]
[s]If you don't have total confidence,[n]it's tough to get a decent conversation[n]out of guys younger than you.[n][w][e]
[s][bup 2 13 65535 1]You don't know how many times I found[n]that out the hard way at Junes...[n][w][e]
[s][bup 2 11 65535 1]But you could pull it off, I bet.[n]Why not try applying for it?[n][w][e]

[msg CHIE_BYTE_3 [Chie]]
[s][bup 3 10 65535 1]Part-time job as a tutor?[n]Oh yeah, I saw that post too.[n][w][e]
[s]But man... Doesn't teaching sound like[n]hard work? I mean, you have to be so[n]diligent, and even more understanding...[n][w][e]
[s][bup 3 13 65535 1]...That's what I always think when[n]someone's tutoring me...[n][w][e]

[msg YUKIKO_BYTE_3 [Yukiko]]
[s][bup 4 21 65535 1]I saw the post on the bulletin board[n]about someone looking for a tutor.[n][w][e]
[s][bup 4 20 65535 1]But I'm awful at teaching other people.[n]I always feel bad for Chie when I try[n]to help her out.[n][w][e]

[msg KANJI_BYTE_3 [Kanji]]
[s][bup 6 10 65535 1]I had a tutor once.[n][w][e]
[s]Guy was a real bastard. He'd lose his[n]temper alla time and kept sighing...[n][w][e]
[s][bup 6 12 65535 1]The hell'd he expect? The reason we[n]hired him is 'cause I didn't get any[n]of that shit![n][w][e]
[s]Why even sign up for the job if you[n]got no understanding of it?[n][w][e]
[s][bup 6 10 65535 1]Maybe it'd good for you then, Senpai.[n]Actually, I kinda want you to teach[n]me too...[n][w][e]

[msg YOSUKE_BYTE_4 [Yosuke]]
[s][bup 2 10 65535 1]By the way, are you still sticking with[n]that part-time job?[n][w][e]
[s][bup 2 11 65535 1]If you get sick of it, you're always[n]welcome at Junes, okay?[n][w][e]
[s][bup 2 13 65535 1]Though... Well, it'd be nice to have[n]you around, but I couldn't recommend[n]it as a friend... yeah.[n][w][e]

[msg CHIE_BYTE_4 [Chie]]
[s][bup 3 14 65535 1]Does your entire allowance really[n]come from part-time jobs?[n][w][e]
[s]That's really mature of you...[n][w][e]
[s][bup 3 10 65535 1]I wonder if I should follow your example[n]and work to cover my snack funds.[n][w][e]

[msg YUKIKO_BYTE_4 [Yukiko]]
[s][bup 4 21 65535 1]You seem to be working hard at your[n]part-time job, [fName]-kun.[n][w][e]
[s]I only ever get to help out my family...[n]You're so lucky.[n][w][e]
[s]You get to meet lots of people working[n]part-time jobs, right? I'd love to do[n]something like that.[n][w][e]

[msg KANJI_BYTE_4 [Kanji]]
[s][bup 6 10 65535 1]Senpai, you're working part-time, right?[n]That's awesome...[n][w][e]
[s]I'd do it too, but... this town's[n]way too small.[n][w][e]
[s][bup 6 13 65535 1]No matter what job I took, I'd end up[n]running into some familiar faces...[n][w][e]

[msg YOSUKE_OTHER_1 [Yosuke]]
[s][bup 2 10 65535 1]Once we're done for today, I'm thinking[n]about stopping by the bookstore.[n][w][e]
[s][bup 2 11 65535 1]There's a series I've been waiting for...[n]I can't wait till the next volume hits.[n][w][e]

[msg CHIE_OTHER_1 [Chie]]
[s][bup 3 14 65535 1]Oh, that's right. It's about time[n]I stopped by the bookstore![n][w][e]
[s][bup 3 11 65535 1]There's a bunch of magazines I wanna[n]check out.[n][w][e]
[s]They never show stuff like Muay Thai[n]or kickboxing on TV![n][w][e]

[msg YUKIKO_OTHER_1 [Yukiko]]
[s][bup 4 21 65535 1]Do you read much, [fName]-kun?[n]Yomenaido has a good variety, so you[n]don't get bored going there.[n][w][e]
[s]You shouldn't underestimate them.[n]Sometimes they'll have books you can't[n]even find in Okina.[n][w][e]

[msg KANJI_OTHER_1 [Kanji]]
[s][bup 6 10 65535 1]I saw you at the bookstore the other[n]day, Senpai.[n][w][e]
[s]Huh? You didn't notice me...?[n]Oh yeah, I was in the back corner[n]looking at the...[n][w][e]
[s][bup 6 14 65535 1]Uhh--N-Never mind![n][w][e]
[s]I-It was just a coincidence! It's a[n]small store, so stuff like that happens![n]Th-That's all![n][w][e]

[msg YOSUKE_OTHER_2 [Yosuke]]
[s][bup 2 10 65535 1]Do you know about Tanaka's Amazing[n]Commodities? It's a home shopping[n]program.[n][w][e]
[s][bup 2 11 65535 1]It seems really shady, but I keep[n]watching it. It's become like a habit[n]of mine.[n][w][e]
[s]I even memorized their theme song.[n][w][e]

[msg CHIE_OTHER_2 [Chie]]
[s][bup 3 11 65535 1]Hey, [fName]-kun. Are you one[n]of those guys who watches home[n]shopping shows?[n][w][e]
[s]You know the one called Tanaka's Amazing[n]Commodities? That's my favorite one now![n][w][e]
[s]Their President runs the show himself,[n]but I hear he's a really important guy.[n][w][e]
[s]He does seem kinda sketchy, but he's[n]supposedly a big donator to charities.[n][w][e]

[msg YUKIKO_OTHER_2 [Yukiko]]
[s][bup 4 20 65535 1]......[n][w][e]
[s]I turned the TV on the other day, and it[n]was showing a home shopping program...[n][w][e]
[s][bup 4 22 65535 1]But I can't remember the tune from it...[n][w][e]
[s]I know the rhythm, but...[n]Ugh, it's on the tip of my tongue...[n][w][e]
[s]I should watch it again some time...[n][w][e]

[msg KANJI_OTHER_2 [Kanji]]
[s][bup 6 10 65535 1]My mom loves those home shopping shows.[n][w][e]
[s]You know the one called Tanaka's[n]Amazing Commodities, right Senpai?[n][w][e]
[s]She says she's a fan of that President,[n]so she keeps watching it even if she[n]don't buy nothing.[n][w][e]

[msg YOSUKE_FREE_SP [Yosuke]]
[s][bup 2 10 65535 1]That reminds me, Kanji's a first-year[n]student, huh?[n][w][e]
[s][bup 2 13 65535 1]Speaking of first-years...[n][w][e]
[s][bup 2 10 65535 1]Hm? Oh, never mind. It's nothing.[n][w][e]

[msg YOSUKE_FREE_SP1 [Yosuke]]
[s][bup 2 10 65535 1]You seem to get be getting along well[n]with Saki-senpai's younger brother.[n][w][e]
[s][bup 2 13 65535 1]I wish I could talk to him too, but...[n]I just can't find the right words to[n]say to him.[n][w][e]
[s]I'll try a bit harder.[n][w][e]

[msg YOSUKE_FREE_SP2 [Yosuke]]
[s][bup 2 10 65535 1]You're on the same committee as Saki-[n]senpai's younger brother, right?[n]I saw you guys the other day.[n][w][e]
[s][bup 2 13 65535 1]You don't think it's hard to talk to[n]him? I wonder if I'm just being too[n]sensitive to his feelings...[n][w][e]
[s]*sigh* Guess I won't be able to talk[n]to him face to face until I get more[n]confident about it...[n][w][e]

[msg YOSUKE_FREE_SP3 [Yosuke]]
[s][bup 2 11 65535 1]Oh yeah, just so you know--Things've[n]been going pretty well between me and[n]Naoki-kun lately.[n][w][e]
[s]He's been by Junes a bunch. He keeps[n]saying how crappy the food is while[n]stuffing his mouth.[n][w][e]
[s]You should come next time too.[n]Let's all grab some grub together![n][w][e]

[msg CHIE_FREE_SP1 [Chie]]
[s][bup 3 13 65535 1]*siiiigh*[n][w][e]
[s]I think I'm running low on beef...[n]I wanna go to Aiya.[n][w][e]
[s]I crave their meaty qing jiao rou si![n][w][e]

[msg CHIE_FREE_SP2 [Chie]]
[s][bup 3 10 65535 1]You go to Aiya a lot too,[n][fName]-kun? I heard from Kou[n]and Daisuke-kun.[n][w][e]
[s][bup 3 11 65535 1]Those two are there a lot too. I think[n]I run into them every single time I go[n]stock up on my beef.[n][w][e]
[s]It's no surprise, though...[n]You get pretty hungry when you're in[n]a sports club![n][w][e]

[msg FLD_ORDER]
[s]Where will you go?[n][w][e]

[sel SCHOOL_SEL top]
[s]Classroom Building, 1F[e]
[s]Classroom Building, 2F[e]
[s]Roof[e]
[s]Practice Building[e]
[s]Go into town[e]
[s]Cancel[e]
[s]Go home[e]

[sel STREET_SEL top]
[s]Shopping District, North[e]
[s]Shopping District, South[e]
[s]Shrine[e]
[s]Leave the shopping district[e]
[s]Cancel[e]

[sel MYHOME_SEL top]
[s]Living room[e]
[s]Your room[e]
[s]Go into town[e]
[s]Go outside[e]
[s]Shopping District[e]
[s]Shrine[e]
[s]Riverbank[e]
[s]Go back home[e]
[s]Cancel[e]
[s]Skip forward in time[e]

[sel SEL_EMBANK top]
[s]Flood Plain[e]
[s]Riverbank[e]
[s]Go into town[e]
[s]Cancel[e]

[sel SEL_EMBANK_NIGHT top]
[s]Shopping District[e]
[s]Shrine[e]
[s]Go back home[e]
[s]Cancel[e]

[sel GMS_SEL top]
[s]Food Court[e]
[s]Go into town[e]
[s]Cancel[e]

[sel STATION_SEL top]
[s]Go back to Inaba[e]
[s]Cancel[e]

[sel SCHOOLROAD_SEL top]
[s]Go into town[e]
[s]Cancel[e]

[sel SNOWMOUNTAIN_SEL top]
[s]Mountain cabin[e]
[s]Go into town[e]
[s]Cancel[e]

[msg HELP_EXIT_MYHOUSE]
[s]Once you leave the house, you won't be[n]able to return until Evening.[n][w][e]

[msg EXIT_MYHOME_OK]
[s]> Go out until evening?[n][w][e]

[msg HELP_GOINTO_HOME]
[s]When you return home, time will[n]automatically advance to Evening.[n][w][e]

[msg GOBACK_HOME_OK]
[s]> Head home for today?[n][w][e]

[msg GOINTO_HOME_STOP]
[s]> You remember that you're supposed to[n]meet the others at the Junes food court.[n][w][e]
[s]> Head to Junes?[n][w][e]

[msg MSG_EXIT_STATION_NANPA]
[s]> You can't just abandon Yosuke and Kanji.[n][w][e]

[msg TEST_STOP_0411]
[s]> Dojima is waiting for you. You shouldn't[n]wander too far off...[n][w][e]

[msg CAUTION_MORE_INFO]
[s]> You feel like you don't have enough[n]to go on... You should talk to more[n]people and gather more information.[n][w][e]

[msg MSG_0213_DONTRETURN_HOME]
[s]> You can't just abandon Marie...[n]You should go to the mountain cabin.[n][w][e]

[msg EXIT_NIGHT_HOUSE_OK]
[s]> What will you do outside at night...?[n][w][e]

[msg EXIT_NIGHT_STREET_OK]
[s]> Where will you go?[n][w][e]

[sel SEL_NIGHT_PLACE top]
[s]Shopping District[e]
[s]Shopping District, North[e]
[s]Shopping District, South[e]
[s]Shrine[e]
[s]Riverbank[e]
[s]Go back home[e]
[s]Cancel[e]

[msg SEL_ORDER_NIGHT_PLAY]
[s]What part-time job will you go to?[n][w][e]

[msg GO_NIGHT_JOB]
[s]> What part-time job will you go to?[n][w][e]

[sel BAITO_WANT2GO_YESNO_KAIK top]
[s]Yes[e]
[s]No[e]

[sel BAITO_WANT2GO_YESNO top]
[s]Yes[e]
[s]Check Social Link rank[e]
[s]No[e]

[msg HLP_COMMU_NEW]
[s][remBup 0]> You are suddenly struck by a vivid[n]memory...[n][w][e]
[s]> The words Igor spoke to you ring in[n]your mind...[n][w][e]
[s][speaker]Igor[n][bup 33 1 0 1]> "As you form bonds by becoming involved[n]with others, your own Social Links will[n]gradually develop.[n][w][e]
[s]> "The power of these Social Links is[n]what will determine your Persona's[n]abilities."[n][w][e]
[s][speaker] [n][remBup 0]> ...You wonder if you can create a[n]Social Link here...[n][w][e]

[msg COMU_PERSONA_DOUZOKUSEI]
[s]> Since you have [clr 1][var 5][clr 0],[n]a Persona of the [var 2] Arcana,[n]you two might get along well...[n][w][e]

[msg COMU_PERSONA_ZOKUSEI]
[s]> [var 0]...[n][var 1] Social Link,[n]rank [clr 2][var 4][clr 0].[n][w][e]
[s]> You will discover Personas with an[n]affinity for the [var 2] Arcana...[n]the [var 3][n][w][e]
[s]> You can see the power of Personas of[n]the [var 2] Arcana...[n][w][e]

[msg PER_KOE]
[s] [var 1], Level [var 0][n] [n] Available skills:[n]  [var 2][n]  [var 3][n]  [var 4][n][w][e]

[msg ZOKUSEI_NOMORE]
[s]> All Personas of this Arcana have[n]been unlocked...[n][w][e]

[msg ZOKUSEI_NOTYET]
[s]> There seems to be some kind of power[n]that remains hidden...[n][w][e]

[msg BAITO_JUNES_KOKUTI]
[s]> You can work at Junes today.[n][w][e]

[msg BAITO_JUNES_INFO]
[s]> If you work at Junes, you might become[n]closer to Yosuke.[n][w][e]

[msg BAITO_JUNES]
[s]> Go work at Junes?[n][w][e]

[msg BAITO_JUNES_YES]
[s]> You decided to work at Junes.[n][w][e]

[msg BAITO_JUNES_NO]
[s]> You decided to skip it.[n][w][e]

[msg BAITO_KATEI_KOKUTI]
[s]> You can work as a tutor today.[n][w][e]

[msg BAITO_KATEI2]
[s]> Tutor today?[n][w][e]

[msg BAITO_KATEI_YES_KAIKINMA]
[s]> You decided to work as a tutor today.[n][w][e]

[msg BAITO_KATEI_YES]
[s][slAffinityInvis 0 10]> You decided to work as a tutor today.[n][w][e]

[msg BAITO_KATEI_NO]
[s]> You decided to skip tutoring.[n][w][e]

[msg BAITO_BYOUIN_KOKUTI]
[s]> You can work as a janitor at the[n]hospital today.[n][w][e]

[msg BAITO_BYOUIN2]
[s]> Go work at the hospital?[n][w][e]

[msg BAITO_BYOUIN_YES_KAIKINM]
[s]> You decided to work at the hospital.[n][w][e]

[msg BAITO_BYOUIN_YES]
[s][slAffinityInvis 0 10]> You decided to work at the hospital.[n][w][e]

[msg BAITO_BYOUIN_MAX]
[s]> Sayoko may not be there anymore...[n]Go work at the hospital anyway?[n][w][e]

[msg BAITO_BYOUIN_NO_KAIKINMA]
[s]> You decided to skip it.[n][w][e]

[msg BAITO_BYOUIN_NO]
[s]> You decided to skip it.[n][w][e]

[msg TURI_EXEC]
[s]> You decided to go fishing tonight.[n][w][e]

[msg TURI_ESA_HAZIKI]
[s]> ...You didn't have [n][item 3 1 1016], though.[n][w][e]

[msg FOODCOURT_STOP]
[s]> The elevator is currently being[n]inspected...[n][w][e]

[msg GOJITU_MADA_YOUSUKE]
[s]> Go to the food court?[n][w][e]

[sel GOJITU_YOUSUKE_SEL top]
[s]Go[e]
[s]Don't go[e]

[msg NAKAMA_ATUMERU]
[s]> Call your friends to meet up at the[n]food court?[n][w][e]

[msg NAKAMA_ATUMERU_FIRST]
[s]> It seems that you can go to the[n]food court from here.[n][w][e]
[s]> Call your friends to meet up at the[n]food court?[n][w][e]

[msg NAKAMA_ATUMERU_HIMA_FIRS]
[s]> Go from the food court into the TV?[n][w][e]

[msg NAKAMA_ATUMERU_TUTO]
[s]Once you call your friends, they will[n]gather at the food court, and you cannot[n]go out with them for that day.[n][w][e]

[msg MSG_LODGE_CALL_MEMBER]
[s]> Call your friends to meet up at the[n]mountain cabin?[n][w][e]

[msg MSG_LODGE_MARIE_D_LOCKED]
[s]> You have no business at the mountain[n]cabin. You shouldn't just go in without[n]any reason.[n][w][e]

[msg MSG_LODGE_MARIE_D_CLOSED]
[s]> You no longer have business at the[n]mountain cabin. You shouldn't just go[n]in without any reason.[n][w][e]

[msg HELP_TO_SHOUTENGAI_FIRST]
[s]Going to the shopping district at night[n]will not cause time to pass. Try enjoying[n]the nightlife.[n][w][e]

[msg STOP_OUTDOOR_DOUJIMA_1 [Dojima]]
[s][bup 11 1 0 1]...And where do you think you're going?[n][w][e]
[s]......[n][w][e]
[s]Listen, I'll only say this once,[n]so listen close.[n][w][e]
[s]Maybe it's normal for kids like you to be[n]goofing around outside at night back in[n]the big city.[n][w][e]
[s]But this isn't the city, it's the[n]countryside. And your mother trusts[n]me to keep you safe.[n][w][e]
[s]You're not a kid anymore. I just have to[n]trust you when you're out of my sight.[n][w][e]
[s]But I can't just let you run around at[n]night. You get me?[n][w][e]
[s]So, that's it. Don't go wandering around[n]at night if you don't have any reason to[n]go out, all right?[n][w][e]

[msg STOP_OUTDOOR_DOUJIMA_2_1 [Dojima]]
[s][bup 11 1 0 1]......[n][w][e]

[msg STOP_OUTDOOR_DOUJIMA_2_2]
[s]> You can feel Dojima exerting his[n]authoritative influence on you...[n][w][e]
[s]> You should give up on going out[n]tonight...[n][w][e]

[msg BAITO_ADMIT_2]
[s]> You can feel Dojima exerting his[n]authoritative influence on you...[n][w][e]
[s]> You should explain that you have a[n]nightly part-time job...[n][w][e]

[msg STOP_OUTDOOR_DOUJIMA_AFT [Dojima]]
[s][bup 11 1 0 1]You finished your errand, right?[n]Where do you think you're going now?[n][w][e]
[s]Don't go wandering around at night if[n]you don't have any reason to go out,[n]all right?[n][w][e]

[msg STOP_OUTDOOR_0411]
[s]> You're tired from the long trip...[n][w][e]
[s]> You shouldn't be walking around outside...[n][w][e]

[msg STOP_OUTDOOR_0412]
[s]> You're still tired from getting used[n]to your new life...[n][w][e]
[s]> You shouldn't be walking around outside...[n][w][e]

[msg STOP_OUTDOOR_0413]
[s]> You're reminded that you made a[n]promise to test out the rumors of[n]this Midnight Channel.[n][w][e]
[s]> You should check it out in your room...[n][w][e]

[msg STOP_OUTDOOR_0414 [Dojima]]
[s][bup 11 1 0 1]Hey, where do you think you're going?[n][w][e]
[s]I told you to go to sleep.[n][w][e]

[msg STOP_OUTDOOR_0415_16]
[s]> It's raining through the night again...[n][w][e]
[s]> You should go back to your room and[n]check the TV...[n][w][e]

[msg STOP_OUTDOOR_0516]
[s]> You should return to your room and[n]rest early today to get ready for tomorrow...[n][w][e]

[msg STOP_OUTDOOR_0618]
[s]> You're exhausted from the school camp...[n]You should go back to your room and rest...[n][w][e]

[msg STOP_OUTDOOR_0723]
[s]> You're exhausted from the constant tests...[n]You should go back to your room and rest...[n][w][e]

[msg STOP_OUTDOOR_0819]
[s]> Tomorrow is the Summer Festival...[n]You should go back to your room and rest...[n][w][e]

[msg STOP_OUTDOOR_0907]
[s]> Tomorrow is the school trip...[n]You should go back to your room and rest...[n][w][e]

[msg STOP_OUTDOOR_1028]
[s]> You should get some rest to make sure[n]you're ready for the Culture Festival[n]tomorrow...[n][w][e]

[msg STOP_OUTDOOR_1029]
[s]> You should get some rest to be ready[n]for the second day of the Culture Festival...[n][w][e]

[msg STOP_OUTDOOR_1203]
[s]> You feel very tired...[n][w][e]
[s]> You should return to your room and[n]get some rest for today...[n][w][e]

[msg STOP_OUTDOOR_1204]
[s]> You should get some rest today to prepare[n]for your investigation tomorrow...[n][w][e]

[msg STOP_OUTDOOR_1205]
[s]> So much happened today...[n]You're very tired...[n][w][e]
[s]> You should return to your room and[n]rest up in order to pursue the true[n]culprit tomorrow...[n][w][e]

[msg STOP_OUTDOOR_1206]
[s]> You should return to your room and rest[n]to get ready for tomorrow...[n][w][e]

[msg STOP_OUTDOOR_1207]
[s]> You should return to your room and rest[n]to get ready for the search...[n][w][e]

[msg STOP_OUTDOOR_1224]
[s]> You should return to your room and rest[n]to get ready for tomorrow...[n][w][e]

[msg STOP_OUTDOOR_0101]
[s]> It's New Year's. You should return to[n]your room and relax...[n][w][e]

[msg STOP_OUTDOOR_0102]
[s]> You feel a chill...[n]Did you catch a cold?[n][w][e]
[s]> You should return to your room and rest...[n][w][e]

[msg STOP_OUTDOOR_0103]
[s]> Your chill seems to have gotten even[n]worse at night...[n][w][e]
[s]> You should return to your room and rest...[n][w][e]

[msg STOP_OUTDOOR_0106]
[s]> The ski trip is tomorrow. You should[n]return to your room and rest early...[n][w][e]

[msg STOP_OUTDOOR_0210]
[s]> The ski trip is tomorrow. You should[n]return to your room and rest early...[n][w][e]

[msg STOP_OUTDOOR_0213]
[s]> You're still tired from the ski trip...[n][w][e]
[s]> You should return to your room and rest...[n][w][e]

[msg STOP_OUTDOOR_0213_MARIE_]
[s]> You're tired from entering the TV...[n][w][e]
[s]> You should return to your room and rest...[n][w][e]

[msg STOP_OUTDOOR]
[s]> It's late. You shouldn't walk around[n]outside at this time of night...[n][w][e]

[msg STOP_OUTDOOR_SITEIBI]
[s]> You shouldn't walk around outside today...[n][w][e]

[msg STOP_OUTDOOR_MAYONAKA_TV]
[s]> You need to return to your room and[n]watch the Midnight Channel...[n][w][e]

[msg STOP_OUTDOOR_DUNGEON_SUM]
[s]> You're tired from entering the TV...[n][w][e]
[s]> You should return to your room and rest...[n][w][e]

[msg HEYA_SUGUNERU_DUNGEON_LA]
[s]> You should return to your room and[n]check out the Midnight Channel...[n][w][e]

[msg HEYA_SUGUNERU]
[s]> You're tired from the long trip...[n][w][e]
[s]> You should rest...[n][w][e]

[msg HEYA_SUGUNERU_0411]
[s]> You're tired from the long trip...[n][w][e]
[s]> You should rest...[n][w][e]

[msg HEYA_SUGUNERU_0412]
[s]> You're still tired from getting used[n]to your new life...[n][w][e]
[s]> You should return to your room[n]and rest...[n][w][e]

[msg HEYA_SUGUNERU_0413]
[s]> The rain falls into the night...[n][w][e]
[s]> You're reminded that you made a[n]promise to test out the rumors of[n]this Midnight Channel.[n][w][e]
[s]> You should check it out in your room...[n][w][e]

[msg HEYA_SUGUNERU_0414]
[s]> You feel sluggish...[n][w][e]
[s]> You should rest early today...[n][w][e]

[msg HEYA_SUGUNERU_0415]
[s]> It's raining today.[n]Something may appear on TV.[n][w][e]
[s]> You should go back to your room and[n]check the TV...[n][w][e]

[msg HEYA_SUGUNERU_0416]
[s]> It's raining through the night again...[n][w][e]
[s]> You should check the Midnight Channel[n]tonight too...[n][w][e]

[msg HEYA_SUGUNERU_0417]
[s]> You're tired from everything that[n]happened today...[n][w][e]
[s]> You should rest a bit in your room...[n][w][e]

[msg HEYA_SUGUNERU_0430]
[s]> The case has wrapped up...[n]You should rest for today.[n][w][e]

[msg HEYA_SUGUNERU_0514]
[s]> It's been a while since it's rained[n]through the night like this.[n][w][e]
[s]> You should check out the[n]Midnight Channel...[n][w][e]

[msg HEYA_SUGUNERU_0515]
[s]> It's raining tonight.[n][w][e]
[s]> You should check out the[n]Midnight Channel...[n][w][e]

[msg HEYA_SUGUNERU_0516]
[s]> You should rest early today to get[n]ready for tomorrow...[n][w][e]

[msg HEYA_SUGUNERU_0618]
[s]> You're exhausted from the school camp...[n]You should go back to your room and rest...[n][w][e]

[msg HEYA_SUGUNERU_0621]
[s]> It's raining tonight.[n][w][e]
[s]> You should check out the[n]Midnight Channel...[n][w][e]

[msg HEYA_SUGUNERU_0623]
[s]> It's raining tonight.[n][w][e]
[s]> You're worried about Rise...[n]You should check out the[n]Midnight Channel...[n][w][e]

[msg HEYA_SUGUNERU_0723]
[s]> You're exhausted from the constant tests...[n]You should go back to your room and rest...[n][w][e]

[msg HEYA_SUGUNERU_0726]
[s]> It's been a while since it's rained[n]through the night like this.[n][w][e]
[s]> You should check out the[n]Midnight Channel...[n][w][e]

[msg HEYA_SUGUNERU_0819]
[s]> Tomorrow is the Summer Festival...[n]You should go back to your room and rest...[n][w][e]

[msg HEYA_SUGUNERU_0907]
[s]> The school trip begins tomorrow.[n]You should get ready and head to[n]bed early...[n][w][e]

[msg HEYA_SUGUNERU_0914]
[s]> It's been a while since it's rained[n]through the night like this.[n][w][e]
[s]> You should check out the[n]Midnight Channel just in case...[n][w][e]

[msg HEYA_SUGUNERU_1028]
[s]> You should rest early today to get[n]ready for the Culture Festival that[n]starts tomorrow...[n][w][e]

[msg HEYA_SUGUNERU_1029]
[s]> You should get some rest to be ready[n]for the second day of the Culture Festival...[n][w][e]

[msg HEYA_SUGUNERU_1202]
[s]> You should rest early today to get[n]ready for tomorrow...[n][w][e]

[msg HEYA_SUGUNERU_1203]
[s]> Will Nanako be all right...?[n][w][e]
[s]> ......[n][w][e]
[s]> Then there's what happened in[n]Namatame's hospital ward...[n][w][e]
[s]> ......[n][w][e]
[s]> The snow that's started to fall,[n]and the fog that won't disappear...[n][w][e]
[s]> What lies ahead from here on...?[n][w][e]
[s]> ......[n][w][e]
[s]> You feel very tired...[n][w][e]
[s]> You should hurry and get some rest[n]for today...[n][w][e]

[msg HEYA_SUGUNERU_1204]
[s]> You should rest early today to get[n]ready for the investigation tomorrow...[n][w][e]

[msg HEYA_SUGUNERU_1205]
[s]> So much happened today...[n]You're very tired...[n][w][e]
[s]> You should rest early today to get[n]ready to pursue the true culprit,[n]starting tomorrow...[n][w][e]

[msg HEYA_SUGUNERU_1206]
[s]> You should rest early today to get[n]ready for the search...[n][w][e]

[msg HEYA_SUGUNERU_1207]
[s]> You should rest early today to get[n]ready for the search...[n][w][e]

[msg HEYA_SUGUNERU_1224]
[s]> You should rest early today to get[n]ready for tomorrow...[n][w][e]
[s]> ......[n][w][e]

[msg HEYA_SUGUNERU_1226]
[s]> It's raining tonight.[n][w][e]
[s]> You should check out the[n]Midnight Channel...[n][w][e]

[msg HEYA_SUGUNERU_1227]
[s]> It's raining tonight.[n][w][e]
[s]> You should check out the[n]Midnight Channel just in case...[n][w][e]

[msg HEYA_SUGUNERU_0101]
[s]> It's New Year's. You should return to[n]your room and relax...[n][w][e]

[msg HEYA_SUGUNERU_0102_000]
[s]> You're tired from walking around greeting[n]everyone for New Year's. You should return[n]to your room and rest...[n][w][e]

[msg HEYA_SUGUNERU_0102_010]
[s]> You feel a chill...[n]Did you catch a cold?[n][w][e]
[s]> You should return to your room[n]and rest...[n][w][e]

[msg HEYA_SUGUNERU_0103_000]
[s]> It's the final day of the New Year's[n]break. You should return to your room[n]and relax...[n][w][e]

[msg HEYA_SUGUNERU_0103_010]
[s]> Your chill seems to have gotten even[n]worse at night...[n][w][e]
[s]> You should return to your room and rest...[n][w][e]

[msg HEYA_SUGUNERU_0106]
[s]> The ski trip is tomorrow. You should[n]return to your room and rest early...[n][w][e]

[msg HEYA_SUGUNERU_0210]
[s]> The ski trip is tomorrow. You should[n]return to your room and rest early...[n][w][e]

[msg HEYA_SUGUNERU_0213]
[s]> You're still tired from the ski trip...[n][w][e]
[s]> You should return to your room and rest...[n][w][e]

[msg HEYA_SUGUNERU_0213_MARIE]
[s]> You're tired from entering the TV...[n][w][e]
[s]> You should return to your room and rest...[n][w][e]

[sel SUGUNERU_SEL_1 top]
[s]Rest[e]
[s]Don't rest yet[e]

[sel SUGUNERU_SEL_2 top]
[s]Watch TV in your room[e]
[s]Not just yet[e]

[sel SUGUNERU_SEL_3 top]
[s]Go to your room and get ready[e]
[s]Not just yet[e]

[sel SUGUNERU_SEL_4 top]
[s]Go to sleep[e]
[s]Not just yet[e]

[msg MSG_HEYA_SUGUNERU_EVT_01]
[s]> ......[n][w][e]
[s]> You feel dizzy...[n][w][e]
[s]> What's going on...?[n][w][e]
[s]> Your vision begins to waver...[n][w][e]
[s]> ......[n][w][e]

[msg MSG_HEYA_SUGUNERU_EVT_02 [Teddie]]
[s][bup 8 14 0 1]Huh...?[n][w][e]

[msg MSG_HEYA_SUGUNERU_EVT_03 [Teddie]]
[s][bup 8 14 0 1]S-S-S-S-Sensei!?[n][w][e]

[msg MSG_HEYA_SUGUNERU_EVT_04]
[s]> You can hear Teddie's voice from[n]far away...[n][w][e]

[msg MSG_0320_GO_HOME_COMU_NO]
[s]> You feel that you haven't finished[n]saying farewell to everyone...[n][w][e]
[s]> Return home and prepare for tomorrow...?[n][w][e]

[msg MSG_0320_GO_HOME_COMU_AL]
[s]> You feel that you have said farewell to[n]everyone precious to you.[n][w][e]
[s]> Return home and prepare for tomorrow...?[n][w][e]

[msg MSG_0320_GO_HOME]
[s]> Should you start heading back home[n]to get ready for tomorrow...?[n][w][e]

[msg MSG_0320_DONTRETURN_HOME]
[s]> You can't leave this town until you[n]defeat Izanami...[n][w][e]

[msg MSG_0320_SEARCH_IZANAMI]
[s]> You have no reason to go here now...[n][w][e]

[msg MSG_0320_SEARCH_DOUJIMA]
[s]> It seems that Dojima and Nanako[n]aren't home...[n][w][e]

[msg MSG_0320_NOMORE_NEED]
[s]> There's no reason for you to be here...[n][w][e]

[msg MSG_0320_TRUEEND_QUESTIO]
[s]> Is there something that you still[n]have to do here...?[n][w][e]

[sel YESNO_TRUEEND_SEL top]
[s]"There is something."[e]
[s]"I'm done here."[e]

[msg MSG_0320_GO_FOODCOURT]
[s]> Might as well stop by the food court[n]one last time... Enter?[n][w][e]

[msg MSG_0320_RETURN_HOME]
[s]> Return home and prepare for tomorrow...?[n][w][e]

[msg MSG_0320_FOODCOURT2HOME_]
[s]> You should have no reason to come[n]here anymore...[n][w][e]
[s]> You feel like there's someone you[n]haven't said your farewells to yet...[n][w][e]

[msg MSG_0320_FOODCOURT2HOME__2]
[s]> You should have no reason to come[n]here anymore...[n][w][e]
[s]> It seems that you're done saying your[n]farewells to those close to you...[n][w][e]
[s]> Should you start heading back home[n]to get ready for tomorrow...?[n][w][e]

[msg MSG_0320_FOODCOURT2HOME__3]
[s]> You should have no reason to come[n]here anymore...[n][w][e]
[s]> It seems that you're done saying your[n]farewells to those close to you...[n][w][e]
[s]> Is there something that you still[n]have to do here...?[n][w][e]

[msg MSG_0320_GO_FOODCOURT_TE]
[s]> You should have no reason to come[n]here anymore...[n][w][e]
[s]> It seems that you're done saying your[n]farewells to those close to you...[n][w][e]
[s]> Might as well stop by the food court[n]one last time... Enter?[n][w][e]

[msg MSG_1205_STOP]
[s]> You need to gather more information...[n]You should walk around town and talk[n]to more people.[n][w][e]

[msg MSG_0213_STOP]
[s]> You have no reason to be here[n]right now...[n][w][e]
[s]> You should go to the mountain cabin[n]to save Marie.[n][w][e]

[msg MSG_0109_STOP]
[s]> Rise and Teddie are gathering information[n]on that other world right now...[n][w][e]
[s]> You shouldn't summon your friends to[n]the food court today...[n][w][e]

[msg EXIT_STATION_OK]
[s]> Leave the station?[n][w][e]

[msg HELP_EXIT_STATION]
[s]When you leave Okina City and return home,[n]time will automatically advance to Evening.[n][w][e]

[msg MSG_EXIT_STATION]
[s]> Leave Okina City and return home?[n][w][e]

[msg YUUKI_DRINK_HAVE]
[s]> You remember that you have a juice that[n]might help develop [clr 1]Courage[clr 0].[n][w][e]

[msg DENTATU_DRINK_HAVE]
[s]> You remember that you have a juice tha[n] might help develop [clr 1]Expression[clr 0].[n][w][e]

[msg KANYOUSA_DRINK_HAVE]
[s]> You remember that you have a juice that[n]might help develop [clr 1]Understanding[clr 0].[n][w][e]

[sel SEL_DRINK top]
[s]Drink [var 0][e]
[s]Drink [var 1][e]
[s]Don't drink anything[e]

[msg DRINK_1 [Teddie]]
[s]You drank [var 0].[n][w][e]

[msg DRINK_2 [Teddie]]
[s]You drank [var 1].[n][w][e]

[msg NOT_DRINK [Teddie]]
[s]You decided not to drink anything.[n][w][e]

[msg TEST_MSG]
[s]TEST[n][w][e]

[msg DEBUG_CHK_NPC]
[s]High: [var 0][n]Low: [var 1][n]Number of NPC that can be placed: [var 2][n][w][e]
[s]Yosuke: [var 3] / Chie: [var 4] / Yukiko: [var 5][n]Kanji: [var 6] / Naoto: [var 7] / Teddie: [var 8][n]Fox: [var 9]  (Where each of them will be placed)[n][w][e]

[msg DEBUG_JUMP_MODE]
[s]Where to?[n][w][e]

[sel TEST_SEL top]
[s]Dream dungeon[e]
[s]Inside Cabin TV[e]
[s]Cancel[e]

[sel DEBUG_SEL top]
[s]Continue to the next floor[e]
[s]Go back to the last floor[e]
[s]Return to the entrance[e]
[s]Cancel[e]

[msg DEBUG_FLOOR_JUMP_HELP]
[s]> Error: A jump point hasn't[n]been specified.[n][w][e]
[s]> Enter the floor you want to jump to[n]in the singles column of the count[n]editor.[n][w][e]

[msg DEBUG_FLOOR_JUMP]
[s]> Jumping to floor [var 0].[n]Okay?[n][w][e]

[msg MSG_NEWYEAR_0103_INFO [Dojima]]
[s][bup 11 1 65535 1]Hey, what are you going to do about[n]your New Year's greetings?[n][w][e]
[s]It's good to relax, but shouldn't you[n]go say hello to all your friends?[n][w][e]
[s][remBup 0]> You feel that you're sure to run into[n]someone if you go out...[n][hideSpeaker][e]
[s]> Will you go out?[n][hideSpeaker][e]

[msg MSG_NEWYEAR_0103_GO_OUT]
[s]> You won't be going very far...[n]It's best if you just walked.[n][w][e]

[msg HEYA_MODORANAI_0103]
[s]> You decided to go out to say your[n]new year's greetings...[n][w][e]

[msg MSG_HOME_0103_COMU_NOEND]
[s]> It seems that there are still people[n]that you haven't said your greetings to?[n][w][e]
[s]> Return home?[n][w][e]

[msg MSG_HOME_0103_COMU_ALLEN]
[s]> It seems that you have greeted everyone[n]you know today...[n][w][e]
[s]> Return home?[n][w][e]

[msg MSG_FACI_0103_HAJIKI]
[s]> You have no reason to be here[n]right now...[n][w][e]

[msg MSG_FACI_0103_COMU_NOEND]
[s]> New year's greetings take priority[n]today...[n][w][e]

[msg MSG_FACI_0103_COMU_ALLEN]
[s]> You're tired from going around greeting[n]everyone. You should return home...[n][w][e]

[msg MSG_1ST_NIGHTSTREET_DOOR]
[s]> You're tired from everything that[n]happened today...[n][w][e]
[s]> You shouldn't go outside today...[n][w][e]

[msg MSG_1ST_NIGHTSTREET_MYRO]
[s]> You've been summoned by Morooka.[n]You can't just ignore him...[n][w][e]

[msg MSG_1ST_NIGHTSTREET_MYHO]
[s]> You've been summoned by Morooka...[n][w][e]
[s]> He said he would be waiting in front[n]of the gas station...[n][w][e]

[msg MSG_1ST_NIGHTSTREET_MYHO_2]
[s]> You've finished your business.[n]Return home?[n][w][e]

[msg MSG_GOJITUDAN_GUIDE_YUKI]
[s]> Come to think of it, you have yet[n]to say goodbye to Yukiko...[n][w][e]
[s]> You should visit the Amagi Inn...[n][w][e]
[s]> You can get to the [clr 2]Amagi Inn[n]from the bus stop at the shopping district[clr 0]...[n][w][e]

[msg MSG_GOJITUDAN_GUIDE_ENGE]
[s]> Come to think of it, you have yet[n]to say goodbye to Yumi...[n][w][e]
[s]> You should visit the drama club...[n][w][e]
[s]> [clr 2]The drama club is in the meeting[n]room on the first floor of the[n]Practice Building[clr 0]...[n][w][e]

[msg MSG_GOJITUDAN_GUIDE_SUIS]
[s]> Come to think of it, you have yet[n]to say goodbye to Ayane...[n][w][e]
[s]> You should visit the band room...[n][w][e]
[s]> [clr 2]The band meets in the music room[n]on the first floor of the[n]Practice Building[clr 0]...[n][w][e]

[msg MSG_GOJITUDAN_GUIDE_BASK]
[s]> Come to think of it, you have yet[n]to say goodbye to Kou and Daisuke...[n][w][e]
[s]> You remember how you went to Aiya[n]with them...[n][w][e]
[s]> You should visit [clr 2]Aiya in the[n]shopping district[clr 0]...[n][w][e]

[msg MSG_GOJITUDAN_GUIDE_SOCC]
[s]> Come to think of it, you have yet[n]to say goodbye to Daisuke and Kou...[n][w][e]
[s]> You remember how you went to Aiya[n]with them...[n][w][e]
[s]> You should visit [clr 2]Aiya in the[n]shopping district[clr 0]...[n][w][e]

[msg MSG_GOJITUDAN_GUIDE_KITU]
[s]> Come to think of it, what has happened[n]to the fox...?[n][w][e]
[s]> You should summon the fox at the[n][clr 2]main building of the shrine[clr 0]...[n][w][e]

[msg MSG_GOJITUDAN_GUIDE_NAOT]
[s]> Come to think of it, you have yet[n]to say goodbye to Naoto...[n][w][e]
[s]> Naoto was always standing around at the[n][clr 2]first floor hallway of the school's[n]Classroom Building[clr 0]...[n][w][e]

[msg MSG_GOJITUDAN_GUIDE_ROUH]
[s]> Come to think of it, what has happened[n]to Hisano...?[n][w][e]
[s]> You should visit the place where you[n]spent time with her...[n][w][e]
[s]> Hisano was always standing around the[n][clr 2]riverbank of Samegawa Flood Plain[clr 0]...[n][w][e]

[msg MSG_GOJITUDAN_GUIDE_HAHA]
[s]> Come to think of it, you have yet[n]to say goodbye to Eri...[n][w][e]
[s]> You should visit the hill where you[n]met her...[n][w][e]
[s]> You can get to the [clr 2]hill from the[n]bus stop at the shopping district[clr 0]...[n][w][e]

[msg MSG_GOJITUDAN_GUIDE_NURS]
[s]> Come to think of it, what has happened[n]to Sayoko...?[n][w][e]
[s]> You should visit the place where you spent[n]time with her...[n][w][e]
[s]> You can get to [clr 2]Inaba Municipal[n]Hospital from the bus stop at the shopping[n]district[clr 0]...[n][w][e]

[msg MSG_GOJITUDAN_GUIDE_YOUS]
[s]> Come to think of it, you have yet[n]to say goodbye to Yosuke and Teddie...[n][w][e]
[s]> You should visit the [clr 2]Junes'[n]food court[clr 0]...[n][w][e]

[msg MSG_GOJITUDAN_GUIDE_DOUJ]
[s]> You should say hello to Dojima...[n][w][e]
[s]> You should visit the[n][clr 2]Dojima residence[clr 0]...[n][w][e]

[msg MSG_GOJITUDAN_GUIDE_NANA]
[s]> You should say hello to Nanako...[n][w][e]
[s]> You should visit the[n][clr 2]Dojima residence[clr 0]...[n][w][e]

[msg MSG_GOJITUDAN_GUIDE_DOUJ_2]
[s]> You should say hello to[n]Dojima and Nanako...[n][w][e]
[s]> You should visit the[n][clr 2]Dojima residence[clr 0]...[n][w][e]

[msg MSG_GOJITUDAN_GUIDE_AI]
[s]> Come to think of it, you have yet[n]to say goodbye to Ai...[n][w][e]
[s]> Ai was always standing around at the[n][clr 2]first floor hallway of the school's[n]Classroom Building[clr 0]...[n][w][e]

[msg MSG_NEWYEAR_GREETING_GUI]
[s]> Come to think of it, what has happened[n]to the fox...?[n][w][e]
[s]> You should summon the fox at the[n][clr 2]main building of the shrine[clr 0]...[n][w][e]

[msg MSG_NEWYEAR_GREETING_GUI_2]
[s]> Come to think of it, you have yet[n]to greet Sayoko...[n][w][e]
[s]> You can get to [clr 2]Inaba Municipal[n]Hospital from the bus stop at the shopping[n]district[clr 0]...[n][w][e]

[msg MSG_NEWYEAR_GREETING_GUI_3]
[s]> Come to think of it, you have yet[n]to greet Sayoko...[n][w][e]
[s]> Though she has left the hospital, you[n]should visit the place where you spent[n]time with her...[n][w][e]
[s]> You can get to [clr 2]Inaba Municipal[n]Hospital from the bus stop at the shopping[n]district[clr 0]...[n][w][e]

[msg MSG_NEWYEAR_GREETING_GUI_4]
[s]> Come to think of it, you have yet[n]to greet Hisano...[n][w][e]
[s]> You should visit the [clr 2]riverbank[n]of Samegawa Flood Plain[clr 0]...[n][w][e]

[msg MSG_NEWYEAR_GREETING_GUI_5]
[s]> Come to think of it, you have yet[n]to greet Hisano...[n][w][e]
[s]> Though she has moved away, you should[n]visit the place where you spent time with[n]her...[n][w][e]
[s]> Hisano was always standing around the[n][clr 2]riverbank of Samegawa Flood Plain[clr 0]...[n][w][e]

[msg MSG_NEWYEAR_GREETING_GUI_6]
[s]> Come to think of it, you have yet[n]to greet Eri...[n][w][e]
[s]> You remember the day she was at the[n]flood plain...[n][w][e]
[s]> You should visit the [clr 2]riverbank[n]of Samegawa Flood Plain[clr 0]...[n][w][e]

[msg MSG_NEWYEAR_GREETING_GUI_7]
[s]> Come to think of it, you have yet[n]to greet Naoto...[n][w][e]
[s]> You remember the days you spent with her...[n][w][e]
[s]> You should visit the [clr 2]riverbank[n]of Samegawa Flood Plain[clr 0]...[n][w][e]

[msg MSG_NEWYEAR_GREETING_GUI_8]
[s]> Come to think of it, you have yet[n]to greet Yosuke...[n][w][e]
[s]> If you visit [clr 2]Junes[clr 0],[n]will you be able to meet him...?[n][w][e]

[msg MSG_NEWYEAR_GREETING_GUI_9]
[s]> Come to think of it, you have yet[n]to greet Yosuke...[n][w][e]

[msg MSG_NEWYEAR_GREETING_GUI_10]
[s]> Come to think of it, you have yet[n]to greet Teddie...[n][w][e]
[s]> If you visit [clr 2]Junes[clr 0],[n]will you be able to meet him...?[n][w][e]

[msg MSG_NEWYEAR_GREETING_GUI_11]
[s]> Come to think of it, you have yet[n]to greet Teddie...[n][w][e]

[msg MSG_NEWYEAR_GREETING_GUI_12]
[s]> Come to think of it, you have yet[n]to greet Marie and Margaret...[n][w][e]
[s]> You should visit the [clr 2]Velvet Room[clr 0]...[n][w][e]

[msg MSG_NEWYEAR_GREETING_GUI_13]
[s]> Come to think of it, you have yet[n]to greet Margaret...[n][w][e]
[s]> You should visit the [clr 2]Velvet Room[clr 0]...[n][w][e]

[msg MSG_NEWYEAR_GREETING_GUI_14]
[s]> Come to think of it, you have yet[n]to greet Marie...[n][w][e]
[s]> You should visit the [clr 2]Velvet Room[clr 0]...[n][w][e]

[msg MSG_NEWYEAR_GREETING_GUI_15]
[s]> Come to think of it, you have yet to [n]greet the residents of the Velvet Room...[n][w][e]
[s]> You should visit the [clr 2]Velvet Room[clr 0]...[n][w][e]

[sel BOSS_SEL1 top]
[s]???[e]
[s]Shadow Yosuke[e]
[s]Shadow Chie[e]
[s]Shadow Yukiko[e]
[s]Shadow Kanji[e]
[s]Shadow Rise[e]
[s]Shadow Teddie[e]
[s]Shadow Mitsuo[e]

[sel SocialLinkSel4 top]
[s]The Seekers of Truth[e]
[s]Teddie[e]
[s]Yosuke[e]
[s]Yukiko[e]
[s]Yukiko (Romance)[e]
[s]Yumi[e]
[s]Yumi (Romance)[e]

[sel HANG_OUT_SEL top]
[s]Adachi (Rank [var 16][var 0])[e]
[s]Ai (Rank [var 17][var 1])[e]
[s]Ayane (Rank [var 19][var 3])[e]
[s]Chie (Rank [var 18][var 2])[e]
[s]Chie (Scooter)[e]
[s]Daisuke (Rank [var 29][var 13])[e]
[s]Dojima (Rank [var 20][var 4])[e]
[s]Eri (Rank [var 20][var 4])[e]
[s]Fox (Rank [var 27][var 11])[e]
[s]Hisano (Rank [var 21][var 5])[e]
[s]Kanji (Rank [var 22][var 6])[e]
[s]Kanji (Scooter)[e]
[s]Kou (Rank [var 29][var 13])[e]
[s]Marie (Rank [var 23][var 7])[e]
[s]Nanako (Rank [var 21][var 5])[e]
[s]Naoki (Rank [var 24][var 8])[e]
[s]Naoto (Rank [var 25][var 9])[e]
[s]Naoto (Scooter)[e]
[s]Rise (Rank [var 26][var 10])[e]
[s]Rise (Scooter)[e]
[s]Sayoko (Rank [var 27][var 11])[e]
[s]Shu (Rank [var 28][var 12])[e]
[s]Teddie (Scooter)[e]
[s]Yosuke (Rank [var 30][var 14])[e]
[s]Yosuke (Scooter)[e]
[s]Yukiko (Rank [var 31][var 15])[e]
[s]Yukiko (Scooter)[e]
[s]Yumi (Rank [var 19][var 3])[e]
[s]Someone else[e]
[s]Nobody[e]

[msg TEDDIE_ALREADY_HERE]
[s]Teddie is nearby.[n][w][e]

[msg CHECK_KUMA [Teddie]]
[s][bup 8 1 0 1]Are you sure you wanna go alone?[n][w][e]

[msg GO_KUMA_YUKIKO [Teddie]]
[s][bup 8 1 0 1]Be careful![n][w][e]

[msg Yukiko_GO_KUMA [Teddie]]
[s][bup 8 1 0 1]Let's go![n][w][e]

[msg Kanji_GO_KUMA [Teddie]]
[s][bup 8 1 0 1]Be careful![n][w][e]

[msg Rise_GO_KUMA [Teddie]]
[s][bup 8 1 0 1]Good luck![n][w][e]

[msg SelectFloorsMsgTeddie [Teddie]]
[s]Which floor?[e]

[msg YukikoReturnConfirmTeddi [Teddie]]
[s]Return to the entrance of Yukiko's Castle?[e]

[msg KanjiReturnConfirmTeddie [Teddie]]
[s]Return to the entrance of the Steamy Bathhouse?[e]

[msg RiseReturnConfirmTeddie [Teddie]]
[s]Return to the entrance of Marukyu Striptease?[e]

[msg MitsuoReturnConfirmTeddi [Teddie]]
[s]Return to the entrance of Void Quest?[e]

[msg NaotoReturnConfirmTeddie [Teddie]]
[s]Return to the entrance of the Secret Laboratory?[e]

[msg NanakoReturnConfirmTeddi [Teddie]]
[s]Return to the entrance of Heaven?[e]

[msg AdachiReturnConfirmTeddi [Teddie]]
[s]Return to the Desolate Bedroom?[e]

[msg IzanamiReturnConfirmTedd [Teddie]]
[s]Return to the entrance of Yomotsu Hirasaka?[e]

[msg MarieReturnConfirmTeddie [Teddie]]
[s]Return to the entrance of the Hollow Forest?[e]

[sel Yukiko_DUNGEON_SEL top]
[s]Strategize[e]
[s]Talk to the others[e]
[s]Talk to Teddie[e]
[s]Talk to Rise[e]
[s]Change battle tactics[e]
[s]Use a [itemVar 3 65535 2] (×[var 1])[e]
[s]Move on to next floor[e]
[s]Return to previous floor[e]
[s]Select floor[e]
[s]Save[e]
[s]Return to Gate[e]
[s]Nothing[e]

[sel Kanji_DUNGEON_SEL top]
[s]Strategize[e]
[s]Talk to the others[e]
[s]Talk to Teddie[e]
[s]Talk to Rise[e]
[s]Change battle tactics[e]
[s]Use a [itemVar 3 65535 2] (×[var 1])[e]
[s]Move on to next floor[e]
[s]Return to previous floor[e]
[s]Select floor[e]
[s]Save[e]
[s]Return to Changing Area[e]
[s]Nothing[e]

[sel Rise_DUNGEON_SEL top]
[s]Strategize[e]
[s]Talk to the others[e]
[s]Talk to Teddie[e]
[s]Talk to Rise[e]
[s]Change battle tactics[e]
[s]Use a [itemVar 3 65535 2] (×[var 1])[e]
[s]Move on to next floor[e]
[s]Return to previous floor[e]
[s]Select floor[e]
[s]Save[e]
[s]Return to Seats[e]
[s]Nothing[e]

[sel Mitsuo_DUNGEON_SEL top]
[s]Strategize[e]
[s]Talk to the others[e]
[s]Talk to Teddie[e]
[s]Talk to Rise[e]
[s]Change battle tactics[e]
[s]Use a [itemVar 3 65535 2] (×[var 1])[e]
[s]Move on to next floor[e]
[s]Return to previous floor[e]
[s]Select floor[e]
[s]Save[e]
[s]Return to Title Screen[e]
[s]Nothing[e]

[sel Naoto_DUNGEON_SEL top]
[s]Strategize[e]
[s]Talk to the others[e]
[s]Talk to Teddie[e]
[s]Talk to Rise[e]
[s]Change battle tactics[e]
[s]Use a [itemVar 3 65535 2] (×[var 1])[e]
[s]Move on to next floor[e]
[s]Return to previous floor[e]
[s]Select floor[e]
[s]Save[e]
[s]Return to Entrance[e]
[s]Nothing[e]

[sel Nanako_DUNGEON_SEL top]
[s]Strategize[e]
[s]Talk to the others[e]
[s]Talk to Teddie[e]
[s]Talk to Rise[e]
[s]Change battle tactics[e]
[s]Use a [itemVar 3 65535 2] (×[var 1])[e]
[s]Move on to next floor[e]
[s]Return to previous floor[e]
[s]Select floor[e]
[s]Save[e]
[s]Return to Pearly Gates[e]
[s]Nothing[e]

[sel Adachi_DUNGEON_SEL top]
[s]Strategize[e]
[s]Talk to the others[e]
[s]Talk to Teddie[e]
[s]Talk to Rise[e]
[s]Change battle tactics[e]
[s]Use a [itemVar 3 65535 2] (×[var 1])[e]
[s]Move on to next floor[e]
[s]Return to previous floor[e]
[s]Select floor[e]
[s]Save[e]
[s]Return to Bedroom[e]
[s]Nothing[e]

[sel Izanami_DUNGEON_SEL top]
[s]Strategize[e]
[s]Talk to the others[e]
[s]Talk to Teddie[e]
[s]Talk to Rise[e]
[s]Change battle tactics[e]
[s]Use a [itemVar 3 65535 2] (×[var 1])[e]
[s]Move on to next floor[e]
[s]Return to previous floor[e]
[s]Select floor[e]
[s]Save[e]
[s]Return to Entrance[e]
[s]Nothing[e]

[sel Marie_DUNGEON_SEL top]
[s]Strategize[e]
[s]Talk to the others[e]
[s]Talk to Teddie[e]
[s]Talk to Rise[e]
[s]Change battle tactics[e]
[s]Use a [itemVar 3 65535 2] (×[var 1])[e]
[s]Move on to next floor[e]
[s]Return to previous floor[e]
[s]Select floor[e]
[s]Save[e]
[s]Return to Entrance[e]
[s]Nothing[e]

[sel Strategize top]
[s]Talk to the others[e]
[s]Talk to Teddie[e]
[s]Talk to Rise[e]
[s]Change battle tactics[e]
[s]Organize party[e]
[s]Call the fox[e]
[s]Never mind[e]

[msg FOX_FIRST_KUMA [Teddie]]
[s][bup 8 3 0 1]Hmm!? What's that weird thing with[n]the red apron?[n][w][e]
[s][bup 8 5 0 1]Huh? Sensei's helper?[n][w][e]
[s]Amazing! Sensei sure knows some[n]neat people![n][w][e]
[s][bup 8 2 0 1]Nice to meet you, Mr. Fox![n]Let's both do our best![n][w][e]

[msg ConfirmGohomTeddie [Teddie]]
[s]Use a [itemVar 3 65535 0] and return to the entrance?[n][e]

[msg NoMoreTeddie [Teddie]]
[s]Wahhh... Sensei, your [itemVar 3 65535 0][n]stash is looking bear![n][w][e]

[sel PartySel top]
[s]Yosuke[e]
[s]Chie[e]
[s]Yukiko[e]
[s]Kanji[e]
[s]Naoto[e]
[s]Teddie[e]
[s]Cancel[e]

[msg ConfirmPartyTeddie [Teddie]]
[s]Confirming party member changes and[n]return to the floor entrance?[e]

[msg SelectMemberMsgTeddie [Teddie]]
[s]Add which member?[e]

[msg ReplaceMemberMsgTeddie [Teddie]]
[s]Replace which member?[e]

[msg RemoveMemberMsgTeddie [Teddie]]
[s]Remove which member?[e]

[msg OptionMsgTeddie [Teddie]]
[s]What will you do?[e]

[msg Square_Menu_Text]
[s]What will you do?[n][w][e]

[sel Square_Menu top]
[s]Quick travel[e]
[s]Mod Menu[e]
[s]Options[e]

[sel Square_Menu_Dng top]
[s]Dungeon options[e]
[s]Mod menu[e]
[s]Options[e]

[msg Mod_Menu_Text]
[s]P4G Mod Menu[n][w][e]

[sel Mod_Menu top]
[s]Call Menu[e]
[s]Player Menu[e]
[s]Flags[e]
[s]Quick travel[e]
[s]Dungeon options[e]
[s]Options[e]

[msg Call_Menu_Text]
[s]Call Menu (Page 1/2)[n][w][e]

[sel Call_Menu_1 top]
[s]Call Field[e]
[s]Call Event[e]
[s]Call Facility[e]
[s]Call Battle[e]
[s]Call Floor[e]

[msg Call_Menu_Text_2]
[s]Call Menu (Page 2/2)[n][w][e]

[sel Call_Menu_2 top]
[s]Call Dungeon[e]
[s]Call Cutscene[e]
[s]Play Credits[e]
[s]Call BGM[e]
[s]Call SFX[e]
[s]Call Flow[e]

[msg Player_Menu_Text_1]
[s]Player Menu (Page 1/2)[n][w][e]

[msg Player_Menu_Text_2]
[s]Player Menu (Page 2/2)[n][w][e]

[sel Player_Menu_1 top]
[s]Change Name[e]
[s]Change Date[e]
[s]Change Yen[e]
[s]Change Items[e]
[s]Loop Current Day[e]

[sel Player_Menu_2 top]
[s]Social Links[e]
[s]Social Stats[e]
[s]Party Members[e]
[s]Refill HP/SP[e]

[msg Facility_Menu_Text]
[s]Facility Menu (Page 1/2)[n][w][e]

[msg Facility_Menu_Text_2]
[s]Facility Menu (Page 2/2)[n][w][e]

[sel Facility_Menu_1 top]
[s]TV Studio[e]
[s]Town Map[e]
[s]Daidara's Shop[e]
[s]Shiroku Shop[e]
[s]Shiroku Pub[e]

[sel Facility_Menu_2 top]
[s]Velvet Room[e]
[s]Junes Foodcourt[e]
[s]Crocofur[e]
[s]Book Shop[e]
[s]Produce Shop[e]

[msg Flag_Menu_Text]
[s]Flag Menu (Page 1/2)[n][w][e]

[msg Flag_Menu_Text_2]
[s]Flag Menu (Page 2/2)[n][w][e]

[sel Flag_Menu top]
[s]Edit Flag[e]
[s]Mass Flag Edit[e]
[s]Edit Count[e]
[s]Complete All Quests[e]

[sel Flag_Menu_2 top]
[s]Renew All Quests[e]
[s]Turn Off Tired Flags[e]
[s]Unlock Entire Town Map[e]
[s]Toggle Date Display[e]

[sel OnOff top]
[s]On[e]
[s]Off[e]
[s]Cancel[e]

[sel PlusOrMinus top]
[s]+[e]
[s]-[e]

[msg Operation]
[s]Which sign?[n][w][e]

[msg SS_Menu_Text]
[s]Social Stats Menu[n][w][e]

[msg Reload]
[s]Use party changes and reload floor?[n][w][e]

[sel SS_Menu top]
[s]Courage[e]
[s]Knowledge[e]
[s]Diligence[e]
[s]Understanding[e]
[s]Expression[e]
[s]Max all stats[e]

[msg SL_Menu_Text]
[s]Social Link Menu[n][w][e]

[sel SL_Menu top]
[s]Level Up SL[e]
[s]Reverse SL[e]
[s]Break SL[e]
[s]Change SL[e]
[s]Add SL[e]

[msg BATTLE_SEL_Text]
[s]Battle Menu[n][w][e]

[sel BATTLE_SEL top]
[s]Manual Input[e]
[s]Boss Select[e]

[msg BOSS_SEL1_Text]
[s]Boss Select (Page 1/2)[n][w][e]

[msg BOSS_SEL2_Text]
[s]Boss Select (Page 2/2)[n][w][e]

[sel BOSS_SEL2 top]
[s]Shadow Naoto[e]
[s]Namatame[e]
[s]Adachi[e]
[s]Ameno-Sagiri[e]
[s]Kusumi-no-Okami[e]
[s]Izanami[e]
[s]Margaret[e]
[s]Marie[e]

[sel SocialLinkSel1 top]
[s]Adachi (Jester)[e]
[s]Adachi (Hunger)[e]
[s]Ai[e]
[s]Ai (Romance)[e]
[s]Ayane[e]
[s]Ayane (Romance)[e]
[s]Chie[e]
[s]Chie (Romance)[e]
[s]Dojima[e]

[sel SocialLinkSel2 top]
[s]Eri[e]
[s]Fellow Athletes (Kou)[e]
[s]Fellow Athletes (Daisuke)[e]
[s]Fox[e]
[s]Hisano[e]
[s]Investigation Team[e]
[s]Kanji[e]
[s]Margaret[e]
[s]Marie[e]

[sel SocialLinkSel3 top]
[s]Marie (Romance)[e]
[s]Naoki[e]
[s]Naoto[e]
[s]Naoto (Romance)[e]
[s]Nanako[e]
[s]Rise[e]
[s]Rise (Romance)[e]
[s]Sayoko[e]
[s]Shu[e]

[msg SL_SEL_Text1]
[s]S.Link Select (Page 1/4)[n][w][e]

[msg SL_SEL_Text2]
[s]S.Link Select (Page 2/4)[n][w][e]

[msg SL_SEL_Text3]
[s]S.Link Select (Page 3/4)[n][w][e]

[msg SL_SEL_Text4]
[s]S.Link Select (Page 4/4)[n][w][e]

[sel Months1 top]
[s]January[e]
[s]February[e]
[s]March[e]
[s]April[e]
[s]May[e]
[s]June[e]

[sel Months2 top]
[s]July[e]
[s]August[e]
[s]September[e]
[s]October[e]
[s]November[e]
[s]December[e]

[msg Month_Text1]
[s]Which month? (Page 1/2)[n][w][e]

[msg Month_Text2]
[s]Which month? (Page 2/2)[n][w][e]

[msg FlagIndicator]
[s]Flag [var 0] is set to [var 1].[n][e]

[msg CountIndicator]
[s]Count [var 0] is set to [var 1].[n][w][e]

[msg NumberIndicator]
[s]Location [var 0] is set to [var 1].[n][w][e]

[msg SquareMenuConfig]
[s][clr 1]Custom Sub Menu Setup[clr 0][n]Please select the features you would like to use.[n]The recommended options are enabled by default.[n][w][e]
[s][clr 1]Custom Sub Menu Setup[clr 0][n]If you change your mind later, don't worry![n]These settings can be changed at any time[n]during normal gameplay.[n][w][e]

[sel ToggleMenu top]
[s]On[e]
[s]Off[e]
[s]Cancel[e]

[sel YesNo top]
[s]Yes[e]
[s]No[e]

[msg SquareMenuOptions_Text]
[s]Options (1/2 Press Back to Exit)[w][e]

[msg SquareMenuOptions_Text_2]
[s]Options (2/2 Press Back to Exit)[w][e]

[sel SquareMenuOptions top]
[s]Mod Menu: [var 0][e]
[s]Quick Travel Plus: [var 1][e]
[s]Mobile Calendar: [var 2][e]
[s]Dungeon Options: [var 3][e]
[s]Find A Friend: [var 4][e]
[s]Save Anywhere: [var 5][e]
[s]Game Over Skip: [var 6][e]
[s]Reap-Balanced Encounters: [var 7][e]
[s]Default Direct Commands: [var 8][e]
[s]Next[e]
[s]Previous[e]

[msg OptionsWarning]
[s]Access the Options Menu again by pressing[n]the [clr 2]Command Menu button[clr 0] from the top level[n]of the Sub Menu.[w][e]

[msg ModMenu_About [Mod Menu (Sierra/ShrineFox)]]
[s]A powerful tool for modders. Enables options for[n]calling of fields and events, toggling of flags,[n]stat editing and much more. Use with caution![e]

[msg QuickTravelPlus_About [Quick Travel Plus (ShrineFox)]]
[s]A quality of life tweak inspired by Persona 5. Expands [n]the fast travel menus (sub menu and map) with more[n]locations for improved overworld traversal.[e]

[msg MobileCalendar_About [Mobile Calendar (ShrineFox)]]
[s]Allows you to view the calendar from anywhere via[n]an additional sub menu option. Best used with the[n]"Useful Calendar" mod as a quality of life tweak.[e]

[msg DungeonOptions_About [Dungeon Options (Tekka)]]
[s]Configurable quality of life tweaks for dungeon[n]exploration. Includes rudiger's "Dungeon Text[n]Fixes". Enable to view the available options.[e]

[msg FindAFriend_About [FindAFriend (AnimatedSwine37)]]
[s]A quality of life tweak to make keeping track of[n]Social Links less tedious. Adds a sub menu option[n]to fast travel to their location when available.[e]

[msg SaveAnywhere_About [Save Anywhere (Tupelov)]]
[s]Save your game from anywhere, straight from the sub[n]menu. Normally, you would only be able to save from[n]designated areas marked by the blue butterflies.[e]

[msg GameOverskip_About [Game Over Skip (Tekka)]]
[s]When enabled, the Velvet Room scene with scrolling[n]text will be skipped should you die. You will be[n]asked instantly whether you would like to retry.[e]

[msg ConsistentReaper_About [Reap-Balanced Encounters (Tekka)]]
[s]A quality of life tweak to remove the randomness[n]from Reaper encounters. The 22nd chest opened will[n]always contain a Reaper. Change floor to reset.[e]

[msg DirectCommands_About [Default Direct Commands (Tekka)]]
[s]When enabled, party member tactics will be set to[n]"Direct Commands" by default, saving you the time[n]spent changing it yourself.[e]

[msg DungeonOptions_Text]
[s]Dungeon Options[e]

[sel DungeonOptions top]
[s]Show Fox: [var 0][e]
[s]Show Floor Select: [var 1][e]
[s]Show Goho-M: [var 2][e]
[s]Show Organize Party: [var 3][e]
[s]Done[e]

[msg ShowFox_About [Fox Option (Tekka)]]
[s]Allows you to purchase healing from the Fox[n]anywhere via an additional sub menu option.[n]Normally you would need to return to the entrance.[e]

[msg FloorSelect_About [Floor Select (Tekka)]]
[s]A quality of life tweak activated after a dungeon's[n]deadline. Allows you to fast travel to any floor,[n]making future visits for quests less tedious.[e]

[msg GohoM_About [Goho-M Option (Tekka)]]
[s]A quality of life tweak inspired by Persona 5.[n]Adds a sub menu option that allows you to use[n]Goho-M's quickly, without searching your items.[e]

[msg OrganizeParty_About [Organize Party (Tekka)]]
[s]A quality of life tweak that allows you to swap[n]party members via a new sub menu option without[n]needing to leave a dungeon.[e]

[msg FindAFriendOptions_Text]
[s]Find A Friend Options[e]

[sel FindAFriendOptions top]
[s]Spoiler-Free Mode: [var 0][e]
[s]Done[e]

[msg SPOILER_TOGGLE [FindAFriend (AnimatedSwine37)]]
[s]If "On", only Social Links you have discovered[n]and initiated Rank 1 with will be shown.[e]

[msg IntroSkipConfig]
[s][clr 1]Prologue Skip Setup[n][clr 0]The opening events of Persona 4 Golden[n]are notoriously long, spanning about 1 to 3[n]hours before real gameplay begins.[w][e]

[msg IntroSkipSelection [Prologue Skip (ShrineFox)]]
[s]Would you like to skip the story exposition[n]and start from April 20? This is not recommended[n]for first-time players.[w][e]

[msg ShowFoxOptions_Text]
[s]Show Fox Option[e]

[sel ShowFoxOptions top]
[s]Use Goho-M: [var 0][e]
[s]Done[e]

[msg ShowFox_GohoM [Fox Goho-M (Tekka)]]
[s]A tweak designed to improve balance. If "On", [n]calling the fox will additionally require [n]a [itemVar 3 65535 2] or [itemVar 3 65535 3].[e]

[msg HANG_OUT_MSG]
[s]Who do you want to see?[n][w][e]

[msg ADACHI_ALREADY_HERE]
[s]Adachi is nearby.[n][w][e]

[msg AI_ALREADY_HERE]
[s]Ai is nearby.[n][w][e]

[msg CHIE_ALREADY_HERE]
[s]Chie is nearby.[n][w][e]

[msg DOJIMA_ALREADY_HERE]
[s]Dojima is nearby.[n][w][e]

[msg AYANE_ALREADY_HERE]
[s]Ayane is nearby.[n][w][e]

[msg YUMI_ALREADY_HERE]
[s]Yumi is nearby.[n][w][e]

[msg BUS_ALREADY_HERE]
[s]The bus stop is nearby.[n][w][e]

[msg HISANO_ALREADY_HERE]
[s]Hisano is nearby.[n][w][e]

[msg KANJI_ALREADY_HERE]
[s]Kanji is nearby.[n][w][e]

[msg MARIE_ALREADY_HERE]
[s]Marie is nearby.[n][w][e]

[msg NANAKO_ALREADY_HERE]
[s]Nanako is nearby.[n][w][e]

[msg NAOKI_ALREADY_HERE]
[s]Naoki is nearby.[n][w][e]

[msg NAOTO_ALREADY_HERE]
[s]Naoto is nearby.[n][w][e]

[msg RISE_ALREADY_HERE]
[s]Rise is nearby.[n][w][e]

[msg KOU_ALREADY_HERE]
[s]Kou is nearby.[n][w][e]

[msg DAISUKE_ALREADY_HERE]
[s]Daisuke is nearby.[n][w][e]

[msg YOSUKE_ALREADY_HERE]
[s]Yosuke is nearby.[n][w][e]

[msg YUKIKO_ALREADY_HERE]
[s]Yukiko is nearby.[n][w][e]

[msg SHRINE_ALREADY_HERE]
[s]The shrine is nearby.[n][w][e]

[msg School_Text]
[s]Yasogami High[n][w][e]

[sel School top]
[s]Classroom Building[e]
[s]Practice Building[e]
[s]Practice Building, 1F[e]
[s]Practice Building, 2F[e]
[s]Class 2-2[e]
[s]Go into town[e]
[s]View calendar[e]
[s]Spend time with...[e]
[s]Save[e]
[s]Cancel[e]

[sel ClassroomBuilding top]
[s]Classroom Building, 1F[e]
[s]Classroom Building, 2F[e]
[s]Classroom Building, 3F[e]
[s]Roof[e]
[s]Cancel[e]

[sel PracticeBuilding top]
[s]Practice Building, 1F[e]
[s]Practice Building, 2F[e]
[s]Cancel[e]

[msg Street_Text]
[s]Town of Inaba[n][w][e]

[sel Street top]
[s]Shopping District[e]
[s]Shopping District, South[e]
[s]Shopping District, North[e]
[s]Shrine[e]
[s]Leave the shopping district[e]
[s]View calendar[e]
[s]Spend time with...[e]
[s]Save[e]
[s]Cancel[e]

[sel ShoppingDistrictDay top]
[s]Shopping District, South[e]
[s]Shopping District, North[e]
[s]Daidara Metalworks[e]
[s]Shiroku Store[e]
[s]Velvet Room[e]
[s]Cancel[e]

[sel StreetNight top]
[s]Shopping District[e]
[s]Shrine[e]
[s]Riverbank[e]
[s]Go back home[e]
[s]View calendar[e]
[s]Spend time with...[e]
[s]Save[e]
[s]Cancel[e]

[sel ShoppingDistrict top]
[s]Shopping District, South[e]
[s]Shopping District, North[e]
[s]Shiroku Pub[e]
[s]Velvet Room[e]
[s]Cancel[e]

[msg MSG_MARIE_VELVET_IN [Marie]]
[s][bup 60 1 0 1]Oh, you're going in? Then I'll go, too.[n][w][e]

[msg MARGARET_GOJITUDAN_01 [Margaret]]
[s][bup 34 1 0 1]Oh... Hello.[n][w][e]

[msg MSG_0320_AFTER_E428002]
[s]> It began raining...[n][w][e]

[msg MSG_0320_GO_HOME_COMU_NO_2]
[s]> You should have no reason to come[n]here anymore...[n][w][e]
[s]> You have yet to speak with some of[n]the people who are close to you.[n][w][e]

[msg MSG_0320_RETURN_HOME2]
[s]> You should have no reason to come[n]here anymore...[n][w][e]
[s]> It's time for you to go back home to[n]prepare for tomorrow...[n][w][e]

[msg MSG_0320_GO_HOME_COMU_AL_2]
[s]> You should have no reason to come[n]here anymore...[n][w][e]
[s]> You now have said goodbye to everyone[n]who is close to you.[n][w][e]
[s]> Is there something that you still[n]have to do here...?[n][w][e]

[msg MSG_0417_VELVET_DONOTENT]
[s]> You have no need to enter here...[n][w][e]

[msg MSG_0320_NOMORE_NEED3]
[s]> There's no reason for you to be here...[n][w][e]

[msg MSG_0320_DOUJIMA_SEARCH]
[s]> You should look for Dojima and Nanako...[n][w][e]

[msg MSG_0320_GO_HOME_COMU_AL_3]
[s]> You should have no reason to come[n]here anymore...[n][w][e]
[s]> You now have said goodbye to everyone[n]who is close to you.[n][w][e]
[s]> It's time for you to go back home to[n]prepare for tomorrow...[n][w][e]

[msg EQUIP_SHOP_STOP]
[s]> A fierce-looking man is single-mindedly[n]pounding on something in the back of the[n]store...[n][w][e]
[s]> You decide not to enter...[n][w][e]

[msg EQUIP_SHOP_CLOSED]
[s]> The store has closed for today...[n][w][e]

[msg MSG_ITEMSHOP_0411]
[s]> A variety of products lines the[n]shelves...[n][w][e]
[s]> A friendly-looking old lady sits behind[n]the counter...[n][w][e]

[msg MSG_0320_NOMORE_NEED2]
[s]> You should have no reason to come[n]here anymore...[n][w][e]

[msg MSG_0320_GO_HOME_COMU_NO_3]
[s]> You should have no reason to come[n]here anymore...[n][w][e]
[s]> You have yet to speak with some of[n]the people who are close to you.[n][w][e]

[msg MSG_0320_GO_HOME_COMU_AL_4]
[s]> You should have no reason to come[n]here anymore...[n][w][e]
[s]> You now have said goodbye to everyone[n]who is close to you.[n][w][e]
[s]> It's time for you to go back home to[n]prepare for tomorrow...[n][w][e]

[msg MSG_0320_GO_HOME_COMU_AL_5]
[s]> You should have no reason to come[n]here anymore...[n][w][e]
[s]> You now have said goodbye to everyone[n]who is close to you.[n][w][e]
[s]> Is there something that you still[n]have to do here...?[n][w][e]

[sel SCHOOL_SEL_HOOK top]
[s]Classroom Building, 1F[e]
[s]Classroom Building, 2F[e]
[s]Roof[e]
[s]Practice Building[e]
[s]Go into town[e]
[s]View calendar[e]
[s]Spend time with...[e]
[s]Save[e]
[s]Cancel[e]
[s]Go home[e]

[sel STREET_SEL_HOOK top]
[s]Shopping District, North[e]
[s]Shopping District, South[e]
[s]Shrine[e]
[s]Leave the shopping district[e]
[s]View calendar[e]
[s]Spend time with...[e]
[s]Save[e]
[s]Cancel[e]

[sel SEL_NIGHT_PLACE_HOOK top]
[s]Shopping District[e]
[s]Shopping District, North[e]
[s]Shopping District, South[e]
[s]Shrine[e]
[s]Riverbank[e]
[s]Go back home[e]
[s]View calendar[e]
[s]Spend time with...[e]
[s]Save[e]
[s]Cancel[e]

[sel MYHOME_SEL_HOOK top]
[s]Living room[e]
[s]Your room[e]
[s]Go into town[e]
[s]Go outside[e]
[s]Shopping District[e]
[s]Shrine[e]
[s]Riverbank[e]
[s]Go back home[e]
[s]View calendar[e]
[s]Spend time with...[e]
[s]Save[e]
[s]Cancel[e]
[s]Skip forward in time[e]

[sel SEL_EMBANK_HOOK top]
[s]Flood Plain[e]
[s]Riverbank[e]
[s]Go into town[e]
[s]View calendar[e]
[s]Spend time with...[e]
[s]Save[e]
[s]Cancel[e]

[sel SEL_EMBANK_NIGHT_HOOK top]
[s]Shopping District[e]
[s]Shrine[e]
[s]Go back home[e]
[s]View calendar[e]
[s]Spend time with...[e]
[s]Save[e]
[s]Cancel[e]

[sel GMS_SEL_HOOK top]
[s]Food Court[e]
[s]Go into town[e]
[s]View calendar[e]
[s]Spend time with...[e]
[s]Save[e]
[s]Cancel[e]

[sel STATION_SEL_HOOK top]
[s]Go back to Inaba[e]
[s]View calendar[e]
[s]Spend time with...[e]
[s]Save[e]
[s]Cancel[e]

[sel SCHOOLROAD_SEL_HOOK top]
[s]Go into town[e]
[s]View calendar[e]
[s]Spend time with...[e]
[s]Save[e]
[s]Cancel[e]

[sel SNOWMOUNTAIN_SEL_HOOK top]
[s]Mountain cabin[e]
[s]Go into town[e]
[s]View calendar[e]
[s]Spend time with...[e]
[s]Save[e]
[s]Cancel[e]

[sel Num_Menu top]
[s]0[e]
[s]1[e]
[s]2[e]
[s]3[e]
[s]4[e]

[sel Num_Menu2 top]
[s]5[e]
[s]6[e]
[s]7[e]
[s]8[e]
[s]9[e]

[sel OnOff_Text top]
[s]Toggle[e]

[msg MSG_1]
[s]1 Digit[n][w][e]

[msg MSG_2]
[s]2 Digits[n][w][e]

[msg MSG_1_Bytes]
[s]1 Digit (Number of Bytes)[n][w][e]

[msg MSG_2_Day]
[s]2 Digits (Day)[n][w][e]

[msg MSG_3]
[s]3 Digits[n][w][e]

[msg MSG_4]
[s]4 Digits[n][w][e]

[msg MSG_5]
[s]5 Digits[n][w][e]

[msg MSG_1_Major]
[s]1 Digit (Major)[n][w][e]

[msg MSG_2_Major]
[s]2 Digits (Major)[n][w][e]

[msg MSG_3_Major]
[s]3 Digits (Major)[n][w][e]

[msg MSG_4_Major]
[s]4 Digits (Major)[n][w][e]

[msg MSG_4_Item]
[s]4 Digits (Item)[n][w][e]

[msg InvalidItem]
[s]Invalid number! Choose value under 2560.[n][w][e]

[msg MSG_2_Item]
[s]2 Digits (#Items)[n][w][e]

[msg MSG_5_Major]
[s]5 Digits (Major)[n][w][e]

[msg MSG_1_Minor]
[s]1 Digit (Minor)[n][w][e]

[msg MSG_2_Minor]
[s]2 Digits (Minor)[n][w][e]

[msg MSG_3_Minor]
[s]3 Digits (Minor)[n][w][e]

[msg MSG_4_Minor]
[s]4 Digits (Minor)[n][w][e]

[msg MSG_5_Minor]
[s]5 Digits (Minor)[n][w][e]

[msg MSG_9_Location]
[s]9 Digits (Location)[n][w][e]

[msg MSG_6]
[s]6 Digits[n][w][e]

[msg MSG_7]
[s]7 Digits (Yen)[n][w][e]

[msg ConfirmNumber]
[s]Confirm [var 0] as selection?[n][e]

[sel ConfirmCancel top]
[s]Confirm[e]
[s]Cancel[e]

[msg ConfirmItem]
[s]Selected item: [itemVar 3 65535 0] × [var 1][e]

[sel OptionSel top]
[s]Add member[e]
[s]Remove member[e]
[s]Finish[e]

[msg ConfirmPartyRise [Rise]]
[s]Confirm party member changes and[n]return to the floor entrance?[e]

[msg SelectMemberMsg]
[s]Add which member?[e]

[msg SelectMemberMsgRise [Rise]]
[s]Add which member?[e]

[msg ReplaceMemberMsg]
[s]Replace which member?[e]

[msg ReplaceMemberMsgRise [Rise]]
[s]Replace which member?[e]

[msg RemoveMemberMsg]
[s]Remove which member?[e]

[msg RemoveMemberMsgRise [Rise]]
[s]Remove which member?[e]

[msg OptionMsg]
[s]What will you do?[e]

[msg OptionMsgRise [Rise]]
[s]What will you do?[e]

[sel TOMB_SEL_HOOK top]
[s]Return to the entrance[e]
[s]Organize party[e]
[s]Daidara[e]
[s]Shiroku Store[e]
[s]Velvet Room[e]
[s]Go back home[e]
[s]Save[e]
[s]Cancel[e]

[sel LIQUEUR_SEL_HOOK top]
[s]Return to the entrance[e]
[s]Organize party[e]
[s]Save[e]
[s]Cancel[e]

[msg SelectFloorsMsg]
[s]Which floor?[e]

[msg SelectFloorsMsgRise [Rise]]
[s]Which floor?[e]

[msg YukikoReturnConfirmRise [Rise]]
[s]Return to the entrance of Yukiko's Castle?[e]

[msg KanjiReturnConfirmRise [Rise]]
[s]Return to the entrance of the Steamy Bathhouse?[e]

[msg RiseReturnConfirmRise [Rise]]
[s]Return to the entrance of Marukyu Striptease?[e]

[msg MitsuoReturnConfirmRise [Rise]]
[s]Return to the entrance of Void Quest?[e]

[msg NaotoReturnConfirmRise [Rise]]
[s]Return to the entrance of the Secret Laboratory?[e]

[msg NanakoReturnConfirmRise [Rise]]
[s]Return to the entrance of Heaven?[e]

[msg AdachiReturnConfirmRise [Rise]]
[s]Return to the Desolate Bedroom?[e]

[msg IzanamiReturnConfirmRise [Rise]]
[s]Return to the entrance of Yomotsu Hirasaka?[e]

[msg MarieReturnConfirmRise [Rise]]
[s]Return to the entrance of the Hollow Forest?[e]

[sel ReturnConfirmSel top]
[s]Return[e]
[s]Don't return[e]

[sel YukikoEntranceSel top]
[s]Enter the castle[e]
[s]Select floor[e]
[s]Organize party[e]
[s]Save[e]
[s]Return to the entrance[e]
[s]Cancel[e]

[sel KanjiEntranceSel top]
[s]Enter the bathhouse[e]
[s]Select floor[e]
[s]Organize party[e]
[s]Save[e]
[s]Return to the entrance[e]
[s]Cancel[e]

[sel RiseEntranceSel top]
[s]Enter the club[e]
[s]Select floor[e]
[s]Organize party[e]
[s]Save[e]
[s]Return to the entrance[e]
[s]Cancel[e]

[sel MitsuoEntranceSel top]
[s]Enter the game[e]
[s]Select floor[e]
[s]Organize party[e]
[s]Save[e]
[s]Return to the entrance[e]
[s]Cancel[e]

[sel NaotoEntranceSel top]
[s]Enter the secret laboratory[e]
[s]Select floor[e]
[s]Organize party[e]
[s]Save[e]
[s]Return to the entrance[e]
[s]Cancel[e]

[sel NanakoEntranceSel top]
[s]Enter Heaven[e]
[s]Select floor[e]
[s]Organize party[e]
[s]Save[e]
[s]Return to the entrance[e]
[s]Cancel[e]

[sel AdachiEntranceSel top]
[s]Enter Magatsu Inaba[e]
[s]Select floor[e]
[s]Organize party[e]
[s]Save[e]
[s]Return to the entrance[e]
[s]Cancel[e]

[sel SHOP_SEL_HOOK top]
[s]Go to Marie[e]
[s]Daidara[e]
[s]Shiroku Store[e]
[s]Velvet Room[e]
[s]Go back home[e]
[s]Save[e]
[s]Cancel[e]
[s]Debug Mode[e]

[sel YukikoFloors1 top]
[s]Yukiko's Castle 1F[e]
[s]Yukiko's Castle 2F[e]
[s]Yukiko's Castle 3F[e]
[s]Yukiko's Castle 4F[e]
[s]Yukiko's Castle 5F[e]
[s]Yukiko's Castle 6F[e]
[s]Next[e]

[sel YukikoFloors2 top]
[s]Yukiko's Castle 6F[e]
[s]Yukiko's Castle 7F[e]
[s]Yukiko's Castle 8F[e]
[s]Previous[e]

[sel KanjiFloors1 top]
[s]Steamy Bathhouse, Bath #1[e]
[s]Steamy Bathhouse, Bath #2[e]
[s]Steamy Bathhouse, Bath #3[e]
[s]Steamy Bathhouse, Bath #4[e]
[s]Steamy Bathhouse, Bath #5[e]
[s]Steamy Bathhouse, Bath #6[e]
[s]Next[e]

[sel KanjiFloors2 top]
[s]Steamy Bathhouse, Bath #6[e]
[s]Steamy Bathhouse, Bath #7[e]
[s]Steamy Bathhouse, Bath #8[e]
[s]Steamy Bathhouse, Bath #9[e]
[s]Steamy Bathhouse, Bath #10[e]
[s]Steamy Bathhouse, Bath #11[e]
[s]Previous[e]
[s]Next[e]

[sel KanjiFloors3 top]
[s]Steamy Bathhouse, Bath #10[e]
[s]Steamy Bathhouse, Bath #11[e]
[s]Previous[e]

[sel RiseFloors1 top]
[s]Marukyu Striptease 1F[e]
[s]Marukyu Striptease 2F[e]
[s]Marukyu Striptease 3F[e]
[s]Marukyu Striptease 4F[e]
[s]Marukyu Striptease 5F[e]
[s]Marukyu Striptease 6F[e]
[s]Next[e]

[sel RiseFloors2 top]
[s]Marukyu Striptease 6F[e]
[s]Marukyu Striptease 7F[e]
[s]Marukyu Striptease 8F[e]
[s]Marukyu Striptease 9F[e]
[s]Marukyu Striptease 10F[e]
[s]Marukyu Striptease 11F[e]
[s]Previous[e]
[s]Next[e]

[sel RiseFloors3 top]
[s]Marukyu Striptease 10F[e]
[s]Marukyu Striptease 11F[e]
[s]Previous[e]

[sel MitsuoFloors1 top]
[s]Void Quest Chapter 1[e]
[s]Void Quest Chapter 2[e]
[s]Void Quest Chapter 3[e]
[s]Void Quest Chapter 4[e]
[s]Void Quest Chapter 5[e]
[s]Void Quest Chapter 6[e]
[s]Next[e]

[sel MitsuoFloors2 top]
[s]Void Quest Chapter 6[e]
[s]Void Quest Chapter 7[e]
[s]Void Quest Chapter 8[e]
[s]Void Quest Chapter 9[e]
[s]Void Quest Endgame[e]
[s]Previous[e]

[sel NaotoFloors1 top]
[s]Secret Laboratory B1F[e]
[s]Secret Laboratory B2F[e]
[s]Secret Laboratory B3F[e]
[s]Secret Laboratory B4F[e]
[s]Secret Laboratory B5F[e]
[s]Secret Laboratory B6F[e]
[s]Next[e]

[sel NaotoFloors2 top]
[s]Secret Laboratory B6F[e]
[s]Secret Laboratory B7F[e]
[s]Secret Laboratory B8F[e]
[s]Secret Laboratory B9F[e]
[s]Previous[e]

[sel NanakoFloors1 top]
[s]Heaven Paradise #1[e]
[s]Heaven Paradise #2[e]
[s]Heaven Paradise #3[e]
[s]Heaven Paradise #4[e]
[s]Heaven Paradise #5[e]
[s]Heaven Paradise #6[e]
[s]Next[e]

[sel NanakoFloors2 top]
[s]Heaven Paradise #6[e]
[s]Heaven Paradise #7[e]
[s]Heaven Paradise #8[e]
[s]Heaven Paradise #9[e]
[s]Heaven Paradise #10[e]
[s]Previous[e]

[sel AdachiFloors1 top]
[s]Magatsu Inaba (1)[e]
[s]Magatsu Inaba (2)[e]
[s]Magatsu Mandala World 1[e]
[s]Magatsu Mandala World 2[e]
[s]Magatsu Mandala World 3[e]
[s]Magatsu Mandala World 4[e]
[s]Next[e]

[sel AdachiFloors2 top]
[s]Magatsu Mandala World 4[e]
[s]Magatsu Mandala World 5[e]
[s]Magatsu Mandala World 6[e]
[s]Magatsu Inaba (Boss Floor)[e]
[s]Previous[e]

[msg ESCAPE_BAN]
[s]> Something is preventing it from[n]working...[n][w][e]

[msg ConfirmGohomRise [Rise]]
[s]Use a [itemVar 3 65535 0] and return to the entrance?[n][e]

[msg NoMoreRise [Rise]]
[s]Looks like you're all out, Senpai.[n]Let's find another way back.[n][w][e]

[msg GOHOM_ERROR]
[s]Unable to determine what dungeon you are in[n]going to Yukiko's Castle as a fallback.[n][w][e]
[s]Please report this bug with the information[n]that the floor number was [var 1].[n][w][e]

[sel PAY_SEL top]
[s]Pay[e]
[s]Don't pay[e]

[msg NEED_GOHOM]
[s]> You don't have a [itemVar 3 65535 0] or [itemVar 3 65535 1]...[n][w][e]
[s]> It's too dangerous to call the fox without[n]an item that can return it to safety.[n][w][e]

[msg NEED_BRANCH]
[s]> You don't have a [itemVar 3 65535 0]...[n][w][e]
[s]> It's too dangerous to call the fox without[n]an item that can return it to safety.[n][w][e]

[msg ITEM_USED]
[s]> Used 1 [itemVar 3 65535 0].[n][w][e]

[msg FOX_FIRST_BAD]
[s]> It followed you all the way here[n]after all...[n][w][e]
[s]> The strange atmosphere seems to be[n]making him uncomfortable...[n][w][e]

[msg FOX_FIRST_NORMAL]
[s]> It followed you all the way here[n]after all...[n][w][e]
[s]> However, he seems not to mind the[n]strange atmosphere...[n][w][e]

[msg FOX_FIRST_GOOD]
[s]> It followed you all the way here[n]after all...[n][w][e]
[s]> It seems to be happy to come along,[n]even in this strange atmosphere...[n][w][e]

[msg FOX_TALK_BAD [Fox]]
[s][bup 9 1 0 1]Grrrr...[n][w][e]

[msg FOX_TALK_NORMAL [Fox]]
[s][bup 9 1 0 1]......[n][w][e]

[msg FOX_TALK_GOOD [Fox]]
[s][bup 9 1 0 1]*yip*[n][w][e]

[sel FOX_SEL top]
[s]Ask for healing[e]
[s]Pat its head[e]
[s]Don't do anything[e]

[msg FOX_FEEL_BAD]
[s]> He doesn't seem too pleased...[n][w][e]

[msg FOX_FEEL_NORMAL]
[s]> He doesn't seem too upset...[n][w][e]

[msg FOX_FEEL_GOOD]
[s]> He seems to be enjoying it...[n][w][e]

[msg RECOVER_OK]
[s]> It seems you need [clr 1][var 0] yen[clr 0][n]for healing...[n]   (You currently have: [clr 1][var 1] yen[clr 0])[n][w][e]

[msg RECOVER_OK_GOHOM]
[s]> It seems you need [clr 1][var 0] yen[clr 0] and [clr 3]1 [itemVar 3 65535 2][clr 0][n]for healing...[n]   (You currently have: [clr 1][var 1] yen[clr 0] and [clr 3][var 3] [itemVar 3 65535 2][clr 0])[n][w][e]

[msg RECOVER_NOT_NEED]
[s]> You don't need healing right now...[n][w][e]

[msg RECOVER_NO_MONEY]
[s]> You don't have enough money...[n][w][e]

[msg RECOVER_START]
[s]> The fox took out a mysterious leaf![n][w][e]

[msg RECOVER_DONE]
[s]> Everyone's SP has been recovered![n][w][e]
[s]> The fox retreated.[n][w][e]

[msg FOX_GIFT [Fox]]
[s][bup 9 1 0 1]*yip*[n][w][e]

[msg GET_ITEM_FOX]
[s]> The fox gave you[n][itemVar 3 65535 0] x [var 1].[n][w][e]

[msg FOX_BAN]
[s]> Something is preventing you from[n]calling the fox...[n][w][e]

[msg FOX_CALL]
[s]> You called for the fox.[n][w][e]
[s]> ...[n][w][e]

[msg FOX_CALL_2]
[s]> ...![n][w][e]

[msg FOX_HELP]
[s]You can now ask the fox for healing, both[n]here at the entrance and [clr 2]within dungeons[clr 0].[n][w][e]
[s]To call the fox within a dungeon,[n]speak to your navigator and select[n]the [clr 2]Strategize[clr 0] option.[n][w][e]

[msg CHECK_RISE [Rise]]
[s][bup 5 10 65535 1]Senpai, are you sure about going[n]in alone?[n][w][e]

[sel EnterAloneSel top]
[s]Enter[e]
[s]Don't enter[e]

[msg Marie_GO_RISE_2 [Rise]]
[s][bup 5 13 65535 1]Senpai, come back safely. Promise me...[n][w][e]

[msg Yukiko_GO_RISE [Rise]]
[s][bup 5 10 65535 1]Okay, let's go![n][w][e]

[msg Kanji_GO_RISE [Rise]]
[s][bup 5 10 65535 1]Good luck! Don't try too hard![n][w][e]

[msg Rise_GO_RISE [Rise]]
[s][bup 5 10 65535 1]Be careful.[n][w][e]

[msg Mitsuo_GO_RISE [Rise]]
[s][bup 5 10 65535 1]Be careful![n][w][e]

[msg Naoto_GO_RISE [Rise]]
[s][bup 5 10 65535 1]Okay, good luck![n][w][e]

[msg Nanako_GO_RISE [Rise]]
[s][bup 5 10 65535 1]Okay, good luck![n][w][e]

[msg Adachi_GO_RISE [Rise]]
[s][bup 5 10 65535 1]Are you ready? Good luck![n][w][e]

[msg Izanami_GO_RISE [Rise]]
[s][bup 5 10 65535 1]Okay, good luck![n][w][e]

[msg Marie_GO_RISE_1 [Rise]]
[s][bup 5 13 65535 1]Be careful, Senpai. I'm getting some[n]bad vibes from here...[n][w][e]

[sel Yukiko_PORTAL_SEL top]
[s]Continue from 19F[e]
[s]Continue from 18F[e]
[s]Continue from 17F[e]
[s]Continue from 16F[e]
[s]Continue from 15F[e]
[s]Continue from 14F[e]
[s]Continue from 13F[e]
[s]Continue from 12F[e]
[s]Continue from 11F[e]
[s]Continue from 10F[e]
[s]Continue from 9F[e]
[s]Continue from 8F[e]
[s]Continue from 7F[e]
[s]Continue from 6F[e]
[s]Continue from 5F[e]
[s]Continue from 4F[e]
[s]Continue from 3F[e]
[s]Continue from 2F[e]
[s]Start from 1F[e]
[s]Quit[e]

[sel Kanji_PORTAL_SEL top]
[s]Continue from Bath #19[e]
[s]Continue from Bath #18[e]
[s]Continue from Bath #17[e]
[s]Continue from Bath #16[e]
[s]Continue from Bath #15[e]
[s]Continue from Bath #14[e]
[s]Continue from Bath #13[e]
[s]Continue from Bath #12[e]
[s]Continue from Bath #11[e]
[s]Continue from Bath #10[e]
[s]Continue from Bath #9[e]
[s]Continue from Bath #8[e]
[s]Continue from Bath #7[e]
[s]Continue from Bath #6[e]
[s]Continue from Bath #5[e]
[s]Continue from Bath #4[e]
[s]Continue from Bath #3[e]
[s]Continue from Bath #2[e]
[s]Start from Bath #1[e]
[s]Quit[e]

[sel Rise_PORTAL_SEL top]
[s]Continue from 19F[e]
[s]Continue from 18F[e]
[s]Continue from 17F[e]
[s]Continue from 16F[e]
[s]Continue from 15F[e]
[s]Continue from 14F[e]
[s]Continue from 13F[e]
[s]Continue from 12F[e]
[s]Continue from 11F[e]
[s]Continue from 10F[e]
[s]Continue from 9F[e]
[s]Continue from 8F[e]
[s]Continue from 7F[e]
[s]Continue from 6F[e]
[s]Continue from 5F[e]
[s]Continue from 4F[e]
[s]Continue from 3F[e]
[s]Continue from 2F[e]
[s]Start from 1F[e]
[s]Quit[e]

[sel Mitsuo_PORTAL_SEL top]
[s]Continue from Chapter 19[e]
[s]Continue from Chapter 18[e]
[s]Continue from Chapter 17[e]
[s]Continue from Chapter 16[e]
[s]Continue from Chapter 15[e]
[s]Continue from Chapter 14[e]
[s]Continue from Chapter 13[e]
[s]Continue from Chapter 12[e]
[s]Continue from Chapter 11[e]
[s]Continue from Endgame[e]
[s]Continue from Chapter 9[e]
[s]Continue from Chapter 8[e]
[s]Continue from Chapter 7[e]
[s]Continue from Chapter 6[e]
[s]Continue from Chapter 5[e]
[s]Continue from Chapter 4[e]
[s]Continue from Chapter 3[e]
[s]Continue from Chapter 2[e]
[s]Start from Chapter 1[e]
[s]Quit[e]

[sel Naoto_PORTAL_SEL top]
[s]Continue from B19F[e]
[s]Continue from B18F[e]
[s]Continue from B17F[e]
[s]Continue from B16F[e]
[s]Continue from B15F[e]
[s]Continue from B14F[e]
[s]Continue from B13F[e]
[s]Continue from B12F[e]
[s]Continue from B11F[e]
[s]Continue from B10F[e]
[s]Continue from B9F[e]
[s]Continue from B8F[e]
[s]Continue from B7F[e]
[s]Continue from B6F[e]
[s]Continue from B5F[e]
[s]Continue from B4F[e]
[s]Continue from B3F[e]
[s]Continue from B2F[e]
[s]Start from B1F[e]
[s]Quit[e]

[sel Nanako_PORTAL_SEL top]
[s]Ascend to Paradise #19[e]
[s]Ascend to Paradise #18[e]
[s]Ascend to Paradise #17[e]
[s]Ascend to Paradise #16[e]
[s]Ascend to Paradise #15[e]
[s]Ascend to Paradise #14[e]
[s]Ascend to Paradise #13[e]
[s]Ascend to Paradise #12[e]
[s]Ascend to Paradise #11[e]
[s]Ascend to Paradise #10[e]
[s]Ascend to Paradise #9[e]
[s]Ascend to Paradise #8[e]
[s]Ascend to Paradise #7[e]
[s]Ascend to Paradise #6[e]
[s]Ascend to Paradise #5[e]
[s]Ascend to Paradise #4[e]
[s]Ascend to Paradise #3[e]
[s]Ascend to Paradise #2[e]
[s]Start from Paradise #1[e]
[s]Quit[e]

[sel Adachi_PORTAL_SEL top]
[s]Continue from 19F[e]
[s]Continue from 18F[e]
[s]Continue from 17F[e]
[s]Continue from 16F[e]
[s]Continue from 15F[e]
[s]Continue from 14F[e]
[s]Continue from 13F[e]
[s]Continue from 12F[e]
[s]Continue from 11F[e]
[s]Continue from 10F[e]
[s]Go to Magatsu Inaba[e]
[s]Continue from World 6[e]
[s]Continue from World 5[e]
[s]Continue from World 4[e]
[s]Continue from World 3[e]
[s]Continue from World 2[e]
[s]Continue from World 1[e]
[s]Go to Magatsu Inaba[e]
[s]Go to Magatsu Inaba[e]
[s]Quit[e]

[sel Izanami_PORTAL_SEL top]
[s]Continue from Path 19[e]
[s]Continue from Path 18[e]
[s]Continue from Path 17[e]
[s]Continue from Path 16[e]
[s]Continue from Path 15[e]
[s]Continue from Path 14[e]
[s]Continue from Path 13[e]
[s]Continue from Path 12[e]
[s]Continue from Path 11[e]
[s]Continue from Path 10[e]
[s]Continue from Path 9[e]
[s]Continue from Path 8[e]
[s]Continue from Path 7[e]
[s]Continue from Path 6[e]
[s]Continue from Path 5[e]
[s]Continue from Path 4[e]
[s]Continue from Path 3[e]
[s]Continue from Path 2[e]
[s]Start from Path 1[e]
[s]Quit[e]

[sel Marie_PORTAL_SEL top]
[s]179[e]
[s]178[e]
[s]177[e]
[s]176[e]
[s]175[e]
[s]174[e]
[s]173[e]
[s]172[e]
[s]171[e]
[s]Enter Memories of Meeting[e]
[s]Enter Memories of Invitation[e]
[s]Enter Memories of Loneliness[e]
[s]Enter Memories of Anger[e]
[s]Enter Memories of Suffering[e]
[s]Enter Memories of Love[e]
[s]Enter Memories of Sorrow[e]
[s]Enter Memories of Grief[e]
[s]Enter Memories of Pain[e]
[s]Enter Memories of Parting[e]
[s]Quit[e]

[msg Yukiko_USE_PORTAL]
[s]Which floor?[e]

[msg Kanji_USE_PORTAL]
[s]Which floor?[n][w][e]

[msg Rise_USE_PORTAL]
[s]Which floor?[n][w][e]

[msg Mitsuo_USE_PORTAL]
[s]How will you proceed?[n][w][e]

[msg Naoto_USE_PORTAL]
[s]Which floor?[n][w][e]

[msg Nanako_USE_PORTAL]
[s]Where will you ascend?[n][w][e]

[msg Adachi_USE_PORTAL]
[s]Where will you go?[n][w][e]

[msg Izanami_USE_PORTAL]
[s]Where will you go?[n][w][e]

[msg Marie_USE_PORTAL]
[s]> What will you do?[n][w][e]

[msg ConfirmFlowCall]
[s]Run UserFlow.flow in[n]"FEmulator\BF\ModMenu\CallFlow\"?[n][e]

[msg UnchangedUserFlow]
[s]UserFlow.flow contains no custom code.[n][w][e]

[sel confirmflow top]
[s]Yes[e]
[s]No[e]

[msg exampleusermessage]
[s]Put your custom text here[n][e]

