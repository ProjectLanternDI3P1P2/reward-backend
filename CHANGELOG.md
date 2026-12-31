# Changelog

## [1.15.0](https://github.com/ProjectLanternDI3P1P2/reward-backend/compare/v1.14.0...v1.15.0) (2026-12-31)


### Added

* **contracts:** promote Reward.Contracts to main (4e707413e9) ([792e81b](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/792e81bea0d8d9c033a9adef703f97b4bcb18c3a))


### Fixed

* **deps:** align protobuf versions for contract promotion ([5844e78](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/5844e78acef9600d21e1f6715f3fa7e7b3eb9cea))

## [1.14.0](https://github.com/ProjectLanternDI3P1P2/reward-backend/compare/v1.13.0...v1.14.0) (2026-12-25)


### Added

* **contracts:** automate contract updates and verify releases in reward ([a9bac48](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/a9bac48785921923246ad61a87b6aeb6b26b97bf))
* **contracts:** automatiser le cycle des contrats de reward ([bd4363f](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/bd4363f486fbc8e9b6276b66586d5bfb482a0cec))

## [1.13.0](https://github.com/ProjectLanternDI3P1P2/reward-backend/compare/v1.12.0...v1.13.0) (2026-12-25)


### Added

* **reward:** settle combat loot and track inventory from authoritative run boundaries ([e6055cd](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/e6055cda9044b8cfa59e50b01fee39a82ad7fb72))


### Fixed

* **ci:** allow GitHub to validate the shared contract maintenance jobs ([6067eee](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/6067eee18e5a32b29775c63627855cea0785abc3))
* **ci:** unblock contract dependency updates on dev ([97d81b1](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/97d81b1cd92d274b53569e9cb4840b08091564b1))
* **reward:** reconcile inventory, loot and wallet evidence ([4301f60](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/4301f60575093ffe39f2a74ad57fc08aa299acd9))
* **reward:** require real victories for loot and share enemy receipts with RPCs ([9170e40](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/9170e40fb9e2161522871268ea264cda7664b86a))

## [1.12.0](https://github.com/ProjectLanternDI3P1P2/reward-backend/compare/v1.11.0...v1.12.0) (2026-12-24)


### Added

* **progression:** confirmer durablement le traitement des victoires ([fb51613](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/fb51613b0744c8f9bffbee3ff8958a2a5c24a9f9))
* **reward:** capture catalogue revisions and private wallet ledger events ([ba55530](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/ba55530fc521c7fc4bc411cb3b3ed018d3ca815a))
* **reward:** journaliser les mouvements d’inventaire et les bilans du lot C ([542d1be](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/542d1becc112e1e57016879a576533f1ebe0c9d2))
* **reward:** persist and confirm each accepted victory for Combat ([6800ca6](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/6800ca62797239246eaffac7198b6d5dc3c8fd34))
* **reward:** publier le catalogue versionné et le registre des portefeuilles ([c16fa87](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/c16fa8728e5b60f3a87fc81dc6331307b9239d00))
* **rewards:** record run inventory evidence and publish revisioned closures ([c55ee02](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/c55ee0203bcd22c7066d5b1b0612a20bd2b626bf))


### Fixed

* clear the open SonarCloud issues ([5093430](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/5093430395854953105bf465f4661260d0f4054a))
* **inventory:** make the item id of an added item explicitly optional in the request ([8a797f3](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/8a797f343433078235029b0ed1458e486b65df5f))
* **logging:** keep the overflow exception when a combat XP roll is rejected ([20df004](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/20df0046fa739b04a70754561fe7972d9e8c59ab))
* **reward:** preserve unknown starting party size for combat XP (lot A) ([5fee055](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/5fee055f34e41e4909a4c2bff97f5528ae96b808))
* **reward:** preserve unknown starting party size in combat XP events ([a9c24e4](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/a9c24e4dec4632e1c0d48f95a6b8f7b6d81f0a88))


### Performance

* **loot:** use the concrete list types inside the handler ([ffc96a1](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/ffc96a1bb4b6ddb92ca6c57f2c047adc1dd5d2cb))
* **messaging:** skip the publisher log arguments when information logs are off ([d6dddc4](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/d6dddc47964554531af08f20159b6fb7c196844a))
* **rewards:** pass the concrete recipient list when sharing the loot ([7f7a591](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/7f7a591bf549edd696af84e72141c75f0fff3b8a))


### Changed

* **api:** drop the Program declaration that ASP.NET Core now generates ([7dfdbf9](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/7dfdbf9ff7eb516b0b33d3b742ad9c352f2045cb))
* **combat:** merge the Include chains of the combat inventory ([e028b60](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/e028b6059b70cb374e9385f3a9db43d57d5751b7))
* **domain:** make DamageCalculator static ([5e3baaa](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/5e3baaa2cb9ca7dd79fa51d97dcdd31d0beacb68))
* **domain:** put the ToCode overloads side by side ([83fb90c](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/83fb90cbe576c9bbfccce10a1c6c48882d2b4ccc))
* **domain:** remove the unused setter of ItemEffect.ItemId ([801644f](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/801644f8887650346736d7683b9f605abe9bc957))
* **inventory:** merge the Include chains of the inventory ([a97e622](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/a97e622f4d87858319c0c9d4048a9bc03f32155a))
* **loot:** iterate over the hero ids when sharing the loot ([2795c32](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/2795c32ae3b6200fda7a3f33fdede12a39bac75e))
* **metrics:** put the OutcomeOf overloads side by side ([6f0cde3](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/6f0cde3af1ef0164c63f845222c5a5e73d99f459))
* **reward:** isolate Dungeon context validation from recipient selection ([1e76a60](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/1e76a60963899101a97370ce838fd89c509f7ebb))

## [1.11.0](https://github.com/ProjectLanternDI3P1P2/reward-backend/compare/v1.10.0...v1.11.0) (2026-12-21)


### Added

* **reward:** add the Life and Moonlight flasks to the catalogue ([3157008](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/3157008deb0536db77944d763638662239ba12f2))
* **reward:** give each hero Life and Moonlight flasks refilled at each run ([7ef7123](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/7ef712319e6ba5cd55ccda7636bf7904a505e65f))
* **reward:** refill the flasks of a hero entering a run ([ce62c8a](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/ce62c8aa0b6361580f7529af392529c1b76ae1cd))


### Fixed

* **reward:** credit the shared loot of a group in stacks ([1431945](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/1431945293904b0d9bced5c2926ce9fd13c6871b))
* **reward:** hold one stack of 32 per potion, vials in the potion slots ([698de59](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/698de5972a6307af91113fe134b8be06c6c36e7b))
* **reward:** keep one stack per potion in the bag, 32 at most ([320137f](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/320137f6dc10fbfe9d98b3f61f52343a2d080d87))

## [1.10.0](https://github.com/ProjectLanternDI3P1P2/reward-backend/compare/v1.9.0...v1.10.0) (2026-12-20)


### Added

* **reward:** group experience malus and shared loot ([0c8b05b](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/0c8b05b8cb95d46368975f2c362fa94caeb8e5a3))
* **reward:** leave the fallen heroes out of the experience ([8923da3](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/8923da3f3c6bd600f52d5a576291ddb200ba9acc))
* **reward:** lower the experience of a group run by 15 percent ([5206063](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/52060632762f06dca5bcfac2947d276a5bbb8c9e))
* **reward:** share an enemy's loot among the group ([5e2af62](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/5e2af62c627c9c7880011f415907d2c1eca645da))
* **reward:** stop sharing with heroes that fell ([2765857](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/2765857a7bf7fa5443cc7b57eca4cc3c04f0b7f5))


### Fixed

* **reward:** reconcile multiplayer with current dev contracts and tests ([14a631a](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/14a631afaeb41b0b3c869550ce8d6db7263e7832))

## [1.9.0](https://github.com/ProjectLanternDI3P1P2/reward-backend/compare/v1.8.0...v1.9.0) (2026-12-18)


### Added

* **reward:** use the current bag in each fight and let a run drink potions for good ([f184202](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/f184202a3192d10f1dff6ef087704152c7f323d5))
* **reward:** use the current bag in each fight and let a run drink potions for good ([c8be1d9](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/c8be1d92b2912a68195fee27f6fe955c66157dfa))

## [1.8.0](https://github.com/ProjectLanternDI3P1P2/reward-backend/compare/v1.7.0...v1.8.0) (2026-12-18)


### Added

* **reward:** describe each item and tell why a hero cannot equip it ([089fd80](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/089fd80c069ce44030b5f265a0b04cb002e12894))
* **reward:** describe each item and tell why a hero cannot equip it ([39e4a75](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/39e4a75d00ee7d643a0f1170e7895dae061a6f41))


### Fixed

* **reward:** drop the consumables without effect from the loot ([860cf68](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/860cf68a7d824eaaf300b584a7f3459b0321e39f))

## [1.7.0](https://github.com/ProjectLanternDI3P1P2/reward-backend/compare/v1.6.0...v1.7.0) (2026-12-16)


### Added

* **inventory:** give items stats, create the bag on the first chest claim ([03c5469](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/03c546974380aee9119e8a99a02ded58744478c4))


### Fixed

* **chest-loot:** create the loot catalogue when the API starts ([b21affe](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/b21affe17f5434e7b49f0cc9df53734db4ab625e))
* **chest-loot:** reserve loot for the first authenticated opener ([a4daf46](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/a4daf468fbd76edd3f922c168f3967b2dc2f758f))

## [1.6.0](https://github.com/ProjectLanternDI3P1P2/reward-backend/compare/v1.5.0...v1.6.0) (2026-12-15)


### Added

* **reward:** persist one XP roll per winning combat ([3746ea0](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/3746ea0862ccea4e3aed866e4f1d53bcc694dcb7))

## [1.5.0](https://github.com/ProjectLanternDI3P1P2/reward-backend/compare/v1.4.1...v1.5.0) (2026-12-15)


### Added

* **contracts:** describe the combat effects of consumables ([4c7cf56](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/4c7cf56b4a756519a111f0b149d9ea542f193118))
* **contracts:** expose the combat inventory snapshot of a hero for a run ([26d918f](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/26d918f32ee7f1417175d637ebe91cbf074e5b03))
* **contracts:** expose the combat inventory snapshot of a hero for a run ([aca8eb0](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/aca8eb0c856da4053c383e7f07cb9282b7a08fcb))


### Fixed

* **inventory:** give every hero a bag ([b75e9bd](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/b75e9bd43059ee805691772dbc2088f99e7fe537))
* **inventory:** give every hero a bag ([46cfda2](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/46cfda2898d906aeef90a26599057e506fbb209f))


### Changed

* **contracts:** drop the antidote consumable effect ([8473f4a](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/8473f4ade8f02a880c8a60e9910d1d293932bdad))
* **reward:** align the combat inventory snapshot with repository conventions ([8379398](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/8379398cda39b4b1381ba2b5c11d62d7be30b5eb))

## [1.4.1](https://github.com/ProjectLanternDI3P1P2/reward-backend/compare/v1.4.0...v1.4.1) (2026-11-27)


### Fixed

* **cd:** pin the shared workflow that pushes with docker push ([3f1c8e5](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/3f1c8e54683ab7b335226922ad87415b866b85ed))
* **cd:** pin the shared workflow that pushes with docker push ([e8e0752](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/e8e075256c37c389727422ac3f1a630c791acda9))

## [1.4.0](https://github.com/ProjectLanternDI3P1P2/reward-backend/compare/v1.3.0...v1.4.0) (2026-11-27)


### Added

* **chest:** prevent loot loss when inventory capacity is insufficient ([de124b2](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/de124b2d266f5c14777d297ee2e770206e0fc435))
* **logging:** emit structured container logs ([e9ea8a2](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/e9ea8a2202222212bad844a53fad8f130a4471bc))
* **logging:** emit structured JSON container logs ([988b9c7](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/988b9c70e9326aeee8b0205587a630be9571cdd5))
* **migrations:** add migration-only command for GitOps jobs ([92562da](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/92562da2dccb7cb6b3d7739d00c9771857a12c5e))
* **reward:** expose group reward distribution of a run ([4e21eaf](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/4e21eaf9d677516a63da2b09f6bd753851430b25))
* **reward:** include enemy loot in the run distribution ([f5ff06e](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/f5ff06e4cddf1b2236a651a9cec8103a12248b1a))
* **rewards:** return the viewer's player ID with the run distribution (US 611) ([9095b7e](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/9095b7e62da232e67da8d164f3478c7923721f29))
* **rewards:** return the viewer's player ID with the run distribution (US 611) ([5aa382e](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/5aa382e3193ca8817c481bfd58251ea01ea07155))


### Fixed

* **cd:** use the shared workflow that signs before any pull ([c6ca2ce](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/c6ca2ceda0e81c6d8055a834d532d3a6a1472973))
* **cd:** use the shared workflow that signs before any pull ([361ba82](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/361ba8298ad6536967b105ccee9a10ac9250429a))
* **docker:** force build platform to linux/amd64 ([45c4a82](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/45c4a829cf43df1d860b7a6200d704ccd1a1176f))
* **docker:** force build platform to linux/amd64 ([e7ebbb1](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/e7ebbb1e3863dbe3cadc1809a36ed03f3d76af3b))
* **errors:** introduce DomainException and stop mapping InvalidOperationException to 409 ([2e7ebe2](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/2e7ebe2edd8b3c59d02be09267a642af7e8c86e3))
* **errors:** introduce DomainException and stop mapping InvalidOperationException to 409 ([f961664](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/f961664bd7fa705b46ae10c80f0a0f9dd7a71c99))
* **rewards:** keep a localhost default for the Player gRPC address ([0c6cf1c](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/0c6cf1c3035afe6adcd8420877d22a9a188c0a53))
* **rewards:** move run participation check behind an application port ([4b47ca6](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/4b47ca67469f96f0b5f6705305a9c5124581c358))
* **rewards:** read the Player gRPC address from configuration only ([1b33a7f](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/1b33a7f9ec9750a8be95d6a6b977f934a05aa86d))
* **rewards:** restrict run summaries to participants ([8e18192](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/8e18192287f1c5e098bd185967ef6d06dc89e09d))
* **rewards:** validate the Player gRPC options on start instead of defaulting to localhost ([b0a7fa2](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/b0a7fa2fcc19a0e1fcc1b8358d23280d44205c56))


### Changed

* **api:** standardize Rewards routes under /api/rewards/v1 ([0c5af69](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/0c5af693e7e9479ff5d46d2e2ffaf8454246a159))
* **chest:** map capacity refusal centrally and name chest log outcomes ([9dbb499](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/9dbb4990214ebe191c59f67d5ee29a5473e354e6))
* **rewards:** align the Player participation client with the other services ([1b730a2](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/1b730a2e0df05050db4d4ae20ff886bb594d320b))

## [1.3.0](https://github.com/ProjectLanternDI3P1P2/reward-backend/compare/v1.2.0...v1.3.0) (2026-10-23)


### Added

* **chest-loot:** expose HTTP generation and address review feedback ([a1a57e8](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/a1a57e8a12cd91fb812baf6366af122a4b7c18d9))
* **chest-loot:** expose immutable chest loot generation over HTTP ([2532c57](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/2532c57e7de56edde826e5d42f8e3301d4fa1269))
* **reward:** grant enemy loot and guarantee a high-rarity item from bosses ([2103143](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/21031438756afd40ce705ac0d69c497b3d530856))


### Fixed

* **cd:** publish images through groupe7 Harbor domain ([ef1df48](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/ef1df480abbde833280c53dbec7414fe76059c59))
* **cd:** publish through private Harbor 10.4.111.200:18443 ([17a6bce](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/17a6bce2b120a2c81a1e30012d3a7303b5ba2b87))
* **cd:** publish through private Harbor endpoint ([7f3f00d](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/7f3f00db87d062152ab796325f2e3eb1a52252f6))
* **cd:** use shared workflow with new Harbor endpoint ([764d077](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/764d077bb98b5cda34046e9267392a9617d96531))
* **chest-loot:** require all HTTP request fields ([971ba69](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/971ba693d101517d0e0227488d562cbfcd3a9233))


### Changed

* **chest-loot:** type seed difficulty and remove added docs ([a3fc833](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/a3fc833aa516f44754ef9622003aa2f9e0de2cb3))
* **reward:** apply review feedback on enemy loot ([8a64e12](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/8a64e124488cda2e2b4cce54a9a6c1afac87014d))
* **reward:** remove legacy chest identity hash ([f8f28bf](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/f8f28bfe61e6ab8be2dc11418b1a3ababa01737e))
* **reward:** use dungeon chest guids directly ([fd7e32e](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/fd7e32e6467723c5c1ffc3dad6455f70fb43748e))
* **reward:** use dungeon chest GUIDs directly ([236717d](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/236717da72c31502b749132c10dd7d3edbc34eaa))

## [1.2.0](https://github.com/ProjectLanternDI3P1P2/reward-backend/compare/v1.1.0...v1.2.0) (2026-10-20)


### Added

* **chest:** claim chest contents into the hero inventory ([5731de6](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/5731de61859d7c164ac6966257d327031c0d299e))
* **inventory:** add hero inventory endpoint ([b9fb0ef](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/b9fb0ef50518ae71e979e358f2869eda7b86bcf9))
* **inventory:** add idempotent item receipt ([a593a07](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/a593a0785d431ef319ebd05888ceea11c91ba2e5))
* **inventory:** consume consumables idempotently ([8a6226c](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/8a6226c4ada25338ceba68c23aef3076623dddab))
* **inventory:** equip eligible items ([7a5e020](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/7a5e02037d3971afcf47e15ebee8452c94d5e5eb))
* **inventory:** expose consumable consumption endpoint ([b5c9216](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/b5c921620df7266cd14fb1952d09bba503a91839))
* **inventory:** expose hero inventory over grpc ([f09e055](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/f09e055c5bef2a25c6036a44ca1571fa0130ccb8))
* **inventory:** expose item equipment endpoint ([97114d9](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/97114d947c3ceedb30deb0619e215969bd2c2f19))
* **inventory:** expose item receipt endpoint ([635e195](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/635e1954bad253beaa48fdc85c52e92dfd24372d))
* **inventory:** expose item removal endpoint ([de38ef4](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/de38ef41c78b95b8038c748742da83961e0e63ae))
* **inventory:** expose item unequipment endpoint ([e7a7c29](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/e7a7c29540a4e66a8447388a5114f6fb66ffe135))
* **inventory:** provide active equipment for combat ([c0e551c](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/c0e551c67c4113016724f2fe95e7a4e5d77d7681))
* **inventory:** report capacity limit reached ([3b4d8bb](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/3b4d8bb0a2f030bf4409f6e78ba56da20bde2710))
* **inventory:** support item removal ([dcab0c3](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/dcab0c3103d111c13d16e839ac575722e812f685))
* **inventory:** support item unequipment ([3a0f821](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/3a0f8219326c2896aa6d8eed07ea0352bce46a01))
* **persistence:** make EF mappings explicit ([4dec759](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/4dec75932a80578c6490b8ba971613e635948314))
* **reward:** add inventory and marketplace domain ([83e43e2](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/83e43e2eda04da7b8309ad7cce0031530dba19e9))
* **reward:** award unique group rewards to one eligible player ([1c056ec](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/1c056ec0137f70c29ce3213ec4edabe44705f1a9))
* **reward:** award unique group rewards to one eligible player ([77aa692](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/77aa692da8ae7e32d5ac697c6d2dfbed2ab22a8c))
* **reward:** generate chest loot by dungeon context ([ebd6a80](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/ebd6a80c3b164a5b7aea0efc7c2c734711ebe4a3))
* **reward:** generate chest loot by dungeon context ([c2ce115](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/c2ce115505509fcd856a6535ea1bc87156952863))
* **seeding:** add development inventory data ([bf6360b](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/bf6360ba9044c08f944f948b4fcb4fbf1463f89a))
* separate package and local Docker builds ([4efc8c6](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/4efc8c6d5a854f702e32f0c4dcce1695cdf6d09c))
* separate package and local Docker builds ([0a89aa0](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/0a89aa00d0b42fb125cf417b5238726ff78e3b6c))


### Fixed

* ci ([cd2a005](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/cd2a005f8655ed662ad239d48469174b5e3c7749))
* compose on Docker ([37ff38a](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/37ff38ae045dbc237727f46c8774c298b8ccd655))
* edit configurations name ([9049a2e](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/9049a2ee5698b9003115d50ddb7dd5413e774c8f))
* error on pull request ([c053a19](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/c053a198cea28d63b54ae61b1438dd140d31fa0e))
* fix error format ([e41bbdc](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/e41bbdc4b22866e6580f70eeab6a0b64c52543eb))
* fix migration ([d84dd7a](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/d84dd7a93768aedb3177c1608366ae8f8500a729))
* fix migration ([77063a4](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/77063a47ab1309dd58b4f862feed213731a5d046))
* **infrastructure:** execute commands in transactions ([84b598e](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/84b598e626480e41c8e0260ec25a7d0557419358))
* **inventory:** address equipment review findings ([470d6bf](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/470d6bf08654f85e82cddb9f0a5c4c7b2660fe1d))
* **persistence:** generate consumable use migration ([d07a186](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/d07a18616291aa547672383e5d6b06870746850f))
* **persistence:** use Guid.Empty as reward hero default ([8d70f52](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/8d70f5282d49bbaa9966bb0dcbb9d16188b982c9))
* renamme combat for reward on pipeline ([be4704f](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/be4704ff56b29b61c0a099558ccc396eccd516d3))
* **reward:** address chest loot sonar findings ([a5d3aec](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/a5d3aec2085d82e9178ac5156bf84e772f8cb385))
* **testing:** isolate integration database options ([a37386e](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/a37386eafe136a102935884e90e7123873319166))


### Changed

* **chest:** address review feedback on claim chest contents ([187ee92](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/187ee92b791d19367d6f5458194f275a75a0df83))
* **inventory:** model equipment item categories ([aa4948a](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/aa4948a1df9535717c81469928b0aa1460f5a584))
* **inventory:** model equipment slot names ([35dadc0](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/35dadc0d832fb395b22635d902fc4eba1c1f2652))
* use enums for inventory domain states ([1433f32](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/1433f322119bd090172849e75c73e664bc11f3f6))
* use enums for inventory domain states ([60d900d](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/60d900d43696293ae5f037b392330d16ecb32682))

## [1.1.0](https://github.com/ProjectLanternDI3P1P2/dotnet-backend-template/compare/v1.0.0...v1.1.0) (2026-09-23)


### Added

* add ef core migration tooling ([b3abca4](https://github.com/ProjectLanternDI3P1P2/dotnet-backend-template/commit/b3abca46187ee86de0eda40e2da4ef26ef68e275))
* add ef core migration tooling ([e62b3f1](https://github.com/ProjectLanternDI3P1P2/dotnet-backend-template/commit/e62b3f12e77dce1622db927db6ad55cceaf05166))
* enforce command transaction boundary ([4096387](https://github.com/ProjectLanternDI3P1P2/dotnet-backend-template/commit/40963875235dde96cbfbe0d22352baf86f1d5255))
* publish player created events through RabbitMQ ([40727b6](https://github.com/ProjectLanternDI3P1P2/dotnet-backend-template/commit/40727b6125a422e1cbbeefaab2d17520c4ce2650))
* publish player created events through RabbitMQ ([cccf22e](https://github.com/ProjectLanternDI3P1P2/dotnet-backend-template/commit/cccf22eebfad251aee42150c4ba83fea8879c20c))

## [1.0.0](https://github.com/ProjectLanternDI3P1P2/dotnet-backend-template/compare/v0.1.1...v1.0.0) (2026-09-22)


### ⚠ BREAKING CHANGES

* **contracts:** release protobuf contracts independently

### Added

* **contracts:** publish protobuf package ([5df7049](https://github.com/ProjectLanternDI3P1P2/dotnet-backend-template/commit/5df7049dcb876f7f821bc58759f0fef43d7e6ec6))
* **contracts:** release protobuf contracts independently ([d7cefcb](https://github.com/ProjectLanternDI3P1P2/dotnet-backend-template/commit/d7cefcb8b517075887b9f33c90c4262bac64a212))
* **grpc:** add infrastructure player client ([00a2531](https://github.com/ProjectLanternDI3P1P2/dotnet-backend-template/commit/00a2531a16d93773e7bed45485eefc608314030a))
* **grpc:** expose player service internally ([b374c80](https://github.com/ProjectLanternDI3P1P2/dotnet-backend-template/commit/b374c80622924deaa333dabc33f350175f8b1e88))
* Mise en place d'un exemple de service GRPC client et serveur ([550c759](https://github.com/ProjectLanternDI3P1P2/dotnet-backend-template/commit/550c759e0f5de9d7d8cebb07b2f489016918cb07))

## [0.1.1](https://github.com/ProjectLanternDI3P1P2/dotnet-backend-template/compare/v0.1.0...v0.1.1) (2026-09-05)


### Fixed

* run the container as the unprivileged app user ([#8](https://github.com/ProjectLanternDI3P1P2/dotnet-backend-template/issues/8)) ([894be3f](https://github.com/ProjectLanternDI3P1P2/dotnet-backend-template/commit/894be3fe28e64218726b2dbc2e2bccb7efb9846b))
