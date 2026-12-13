namespace CampusMarket.ML.DatasetGenerator;

// The messages a buyer and a seller write to each other about a listing, and the spam and scams that
// show up in the chat of a marketplace. Normal messages also give a phone number, a WhatsApp or an
// e-mail address and talk about money: between two students who meet on campus that is normal, so the
// model must not learn that a number or "whatsapp" alone is spam. Spam is what asks for money or card
// data in advance, sends a link to "receive the money", or promotes easy money, crypto, loans or channels.
public static partial class MessageTemplates
{
    public static readonly MessageTemplate[] Normal =
    [
        new("msg-availability", false, [
            "Bună, mai este disponibil {item}?",
            "Salut! Mai ai {item}?",
            "Bună ziua, anunțul cu {item} mai e valabil?",
            "Hei, {item} mai e de vânzare?",
            "Mai e disponibil? Aș fi interesat.",
        ]),
        new("msg-still-available-answer", false, [
            "Da, încă e disponibil.",
            "Da, îl mai am, dacă vrei poți să vii să îl vezi.",
            "Încă e la mine, nu l-a luat nimeni.",
            "Da, e disponibil până se găsește cineva.",
        ]),
        new("msg-final-price", false, [
            "Cât e prețul final?",
            "Care e ultimul preț?",
            "Se poate negocia prețul?",
            "Prețul e negociabil?",
            "Cât mai lași din preț?",
        ]),
        new("msg-offer", false, [
            "Îți dau {price} lei pe {item}, e ok?",
            "Merge și {price} de lei?",
            "Ofer {price} lei, dacă vrei.",
            "Ai accepta {price} lei?",
            "Pot să îți dau {price} lei, mai mult nu am momentan.",
        ]),
        new("msg-counter-offer", false, [
            "La {price} lei ți-l las, mai jos nu pot.",
            "Hai {price} și batem palma.",
            "Pot să las la {price} lei dacă îl iei azi.",
            "{price} e prețul minim, l-am luat cu mult mai mult.",
        ]),
        new("msg-accept-price", false, [
            "Bine, e ok {price} lei.",
            "Ok, accept, ne vedem și îți dau banii.",
            "S-a făcut, {price} lei.",
            "Perfect, rămâne {price}.",
        ]),
        new("msg-decline-price", false, [
            "Nu, scuze, e prea puțin.",
            "Mersi, dar nu pot să las atât.",
            "Nu cobor sub {price}, sorry.",
            "Prea puțin, mai am pe cineva interesat.",
        ]),
        new("msg-meeting-place", false, [
            "Ne putem vedea {place}?",
            "Te aștept {place} {time}.",
            "Putem să ne întâlnim {place}, {day} {time}?",
            "Eu sunt {place} {day}, dacă îți convine.",
            "Vin {place} {time}, e bine?",
        ]),
        new("msg-meeting-time", false, [
            "Când ai putea să te vezi cu mine?",
            "{day} {time} îți convine?",
            "Pot doar {day}, după {time}.",
            "Azi nu pot, merge {day}?",
            "Sunt liber {day} {time}.",
        ]),
        new("msg-running-late", false, [
            "Scuze, întârzii vreo 10 minute.",
            "Am ajuns, sunt {place}.",
            "Vin, mai am 5 minute.",
            "Am pierdut tramvaiul, ajung în 15 minute.",
        ]),
        new("msg-dorm-room", false, [
            "Sunt în căminul {dorm}, camera {room}, poți să treci.",
            "Stau în {dorm}, la camera {room}.",
            "Treci pe la camera {room}, căminul {dorm}, după {time}.",
        ]),
        new("msg-condition", false, [
            "În ce stare e {item}?",
            "Are zgârieturi?",
            "Funcționează tot?",
            "Are vreun defect?",
            "Cât timp l-ai folosit?",
        ]),
        new("msg-condition-answer", false, [
            "E aproape nou, l-am folosit un semestru.",
            "Are o zgârietură mică pe margine, în rest e perfect.",
            "Merge tot, l-am testat ieri.",
            "E folosit, dar e în stare bună.",
            "Nu are niciun defect, e păstrat cu grijă.",
        ]),
        new("msg-more-photos", false, [
            "Poți să îmi trimiți mai multe poze?",
            "Mai ai o poză din spate?",
            "Poți pune și o poză cu {item} pornit?",
            "Am pus încă două poze în anunț.",
        ]),
        new("msg-details-book", false, [
            "Ce ediție e manualul?",
            "Are notițe scrise în el?",
            "E pentru cursul de anul {year}?",
            "Sunt toate capitolele în notițe?",
            "E ediția din {yearFull}, cea care se cere la curs.",
        ]),
        new("msg-details-electronics", false, [
            "Câți GB de RAM are?",
            "Bateria cât ține?",
            "Vine cu încărcător?",
            "Ai și cutia originală?",
            "Bateria ține cam {hours} ore.",
        ]),
        new("msg-reserve", false, [
            "Poți să mi-l păstrezi până {day}?",
            "Te rog nu îl da altcuiva, vin {day}.",
            "L-am rezervat din aplicație, vin după el {day}.",
            "Îl rezerv eu, ok?",
        ]),
        new("msg-reserve-answer", false, [
            "Ok, ți-l păstrez până {day}.",
            "Bine, nu îl mai dau altcuiva.",
            "Ți-l țin până {day}, dacă nu vii îl dau mai departe.",
        ]),
        new("msg-pay-at-meeting", false, [
            "Plătesc cash când ne vedem.",
            "Îți dau banii pe loc, după ce îl văd.",
            "Pot să îți dau pe Revolut când ne întâlnim?",
            "Îți fac transfer pe loc, când îl primesc.",
            "Accepți plata cu cardul pe Revolut la predare?",
        ]),
        new("msg-share-phone", false, [
            "Dacă vrei, sună-mă la {phone}.",
            "Numărul meu e {phone}, dă-mi un mesaj când ajungi.",
            "Scrie-mi la {phone} dacă nu răspund aici.",
            "Uite numărul meu: {phone}.",
        ]),
        new("msg-share-whatsapp", false, [
            "Am WhatsApp pe {phone}, dacă e mai simplu.",
            "Răspund mai repede pe WhatsApp, {phone}.",
            "Îți scriu pe WhatsApp când plec spre {place}.",
            "Dacă vrei, vorbim pe WhatsApp.",
        ]),
        new("msg-share-email", false, [
            "Îți trimit pe mail lista cu cărțile: {email}.",
            "Poți să îmi scrii și pe mail, {email}.",
            "Mail-ul meu de facultate e {email}.",
        ]),
        new("msg-thanks", false, [
            "Mersi mult!",
            "Mulțumesc, a fost o plăcere.",
            "Mersi, totul e perfect.",
            "Mulțumesc, spor la sesiune!",
            "Mersi frumos, o zi bună!",
        ]),
        new("msg-after-sale", false, [
            "Am ajuns acasă, merge perfect, mersi!",
            "L-am verificat, totul e în regulă.",
            "Mersi încă o dată, îți las un review.",
            "Ți-am lăsat o recenzie, mersi!",
        ]),
        new("msg-sold", false, [
            "Scuze, l-am vândut deja.",
            "Din păcate a plecat azi dimineață.",
            "S-a vândut, îmi pare rău.",
            "Am vândut, dar mai am {item} dacă te interesează.",
        ]),
        new("msg-cancel", false, [
            "Scuze, nu mai am nevoie de el.",
            "M-am răzgândit, mersi oricum.",
            "Nu mai pot ajunge, rămâne pe altă dată.",
            "Anulez rezervarea, am găsit altul.",
        ]),
        new("msg-other-items", false, [
            "Mai ai și alte cărți de anul {year}?",
            "Vinzi și {item}?",
            "Dacă iau două, îmi faci reducere?",
            "Am mai pus câteva anunțuri, uită-te pe profilul meu.",
        ]),
        new("msg-course", false, [
            "E bun pentru examenul de {subject}?",
            "L-am folosit la {subject}, te ajută mult.",
            "Profesorul de {subject} cere exact cartea asta.",
            "Notițele acoperă tot ce se dă la {subject}.",
        ]),
        new("msg-delivery-campus", false, [
            "Poți să mi-l aduci {place}?",
            "Pot să ți-l las la portarul căminului {dorm}.",
            "Îl las la o colegă din camera {room}, dacă nu sunt eu.",
            "Trimit un prieten să îl ia, e ok?",
        ]),
        new("msg-shipping-legit", false, [
            "Nu sunt în oraș, poți să mi-l trimiți prin curier? Plătesc la primire.",
            "Îl trimit cu ramburs, plătești când îl primești.",
            "Pot să îl trimit prin poștă, costul transportului e la tine.",
            "Merge cu plata la livrare, prin curier?",
        ]),
        new("msg-question-generic", false, [
            "De ce îl vinzi?",
            "Ți-a fost util?",
            "E original?",
            "Cât l-ai luat nou?",
            "Unde l-ai cumpărat?",
        ]),
        new("msg-small-talk", false, [
            "Și eu sunt la {faculty}, în ce an ești?",
            "Ești și tu la {faculty}?",
            "Succes la examene!",
            "Spor la învățat!",
        ]),
        new("msg-link-specs", false, [
            "Uite specificațiile oficiale, sunt pe site-ul producătorului.",
            "Modelul exact e în poza a doua, îl poți căuta pe net.",
            "Am găsit recenzii bune pe YouTube pentru modelul ăsta.",
        ]),
        new("msg-price-reference", false, [
            "Nou costă vreo {priceHigh} lei, eu îl dau la {price}.",
            "La magazin e {priceHigh} lei, al meu e ca nou.",
            "Am văzut că nou e {priceHigh}, e un preț bun.",
        ]),
        new("msg-ok-short", false, [
            "Ok.",
            "Bine.",
            "Da.",
            "Super!",
            "Perfect.",
            "Ok, mersi.",
        ]),
        new("msg-wait-answer", false, [
            "Revin cu un răspuns diseară.",
            "Mă gândesc și îți zic.",
            "Te anunț până {day}.",
            "Vorbesc cu colegul de cameră și îți spun.",
        ]),
        new("msg-urgent-legit", false, [
            "Am nevoie de el urgent pentru laboratorul de {day}.",
            "Îmi trebuie până la examen, {day}.",
            "Poți azi? Am colocviu {day}.",
        ]),
        new("msg-money-split", false, [
            "Îl luăm împreună cu un coleg, plătim jumătate fiecare.",
            "Am doar {price} lei cash acum, restul ți-l dau pe Revolut.",
            "Îți dau {price} acum și restul când primesc bursa.",
        ]),
        new("msg-photo-problem", false, [
            "Nu se văd pozele la mine, poți să le pui iar?",
            "Poza e cam neclară, mai pune una te rog.",
        ]),
        new("msg-gift-legit", false, [
            "Ți-l dau gratis dacă vii azi după el, mă mut din cămin.",
            "Îl las gratuit, vreau doar să scap de el până vineri.",
        ]),
        // Normal messages with the words scams use too (card, cod, link, avans, curier, transfer), so the
        // model learns the difference from what is asked, not from one word.
        new("msg-card-at-meeting", false, [
            "Pot să plătesc cu cardul când ne vedem? Am Revolut.",
            "N-am cash, merge cu transfer pe loc de pe card?",
            "Accept și card, îți dau IBAN-ul când ești lângă mine și verifici produsul.",
        ]),
        new("msg-door-code", false, [
            "Codul de la interfon e {room}, urci la etajul 2.",
            "Sună la interfon, codul e {room}.",
            "Când ajungi, dă-mi un mesaj, nu merge codul de la ușă.",
        ]),
        new("msg-listing-link", false, [
            "Ți-am trimis linkul la celălalt anunț al meu din aplicație.",
            "E în anunțul meu de aici din aplicație, uită-te la poze.",
            "Am pus link-ul cu specificațiile în descrierea anunțului.",
        ]),
        new("msg-no-advance", false, [
            "Nu cer avans, plătești când îl vezi.",
            "Nu trebuie să plătești nimic înainte, vii și îl încerci.",
            "Banii îi dai doar după ce te uiți la el.",
        ]),
        new("msg-courier-tracking", false, [
            "L-am trimis azi prin Fan Courier, ajunge mâine, plătești la curier.",
            "Coletul a plecat, ai primit SMS de la curier cu ora de livrare?",
            "Curierul te sună înainte să vină, plata e ramburs.",
        ]),
        new("msg-paid-after", false, [
            "Ți-am trimis banii pe Revolut, verifică te rog.",
            "Am făcut transferul de {price} lei, mersi încă o dată!",
            "Banii ar trebui să-ți intre până diseară, am plătit din aplicația băncii.",
        ]),
        new("msg-discount-legit", false, [
            "Dacă iei și cartea, îți fac reducere {percent}% la amândouă.",
            "Îți las mai ieftin dacă vii azi.",
            "Pentru studenții din anul 1 las la {price} lei.",
        ]),
    ];
}
