# Changelog

## [16.0.0](https://github.com/ProjectLanternDI3P1P2/reward-backend/compare/contracts-v15.0.0...contracts-v16.0.0) (2026-12-31)


### Added

* **contracts:** promote Reward.Contracts to main (4e707413e9) ([792e81b](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/792e81bea0d8d9c033a9adef703f97b4bcb18c3a))
* **contracts:** promote Reward.Contracts to main (4e707413e9) ([afd20c7](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/afd20c7759954fb2293708e465fd5e83b92e6b2c))

## [15.0.0](https://github.com/ProjectLanternDI3P1P2/reward-backend/compare/contracts-v14.0.0...contracts-v15.0.0) (2026-12-30)


### Added

* **contracts:** promote Reward.Contracts to main (370a64e738) ([fa1d537](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/fa1d537ff1bb8ba13142410dcaf85ed7114ee2b2))
* **contracts:** promote Reward.Contracts to main (370a64e738) ([bfe2a3e](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/bfe2a3e0ac441a9e5bb9b96dd129bb90c0bb16c0))

## [14.0.0](https://github.com/ProjectLanternDI3P1P2/reward-backend/compare/contracts-v13.0.0...contracts-v14.0.0) (2026-12-26)


### Added

* **contracts:** promote Reward.Contracts to main (eb566f1dcb) ([0e077fe](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/0e077feea7f48398a26834bbfe153011d2fa771f))
* **contracts:** promote Reward.Contracts to main (eb566f1dcb) ([a6a4043](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/a6a404360e4c9e171e511899c3a9c4e855792546))

## [13.0.0](https://github.com/ProjectLanternDI3P1P2/reward-backend/compare/contracts-v12.0.0...contracts-v13.0.0) (2026-12-25)


### Added

* **contracts:** expose run inventory boundaries and combat loot attribution ([ddb499d](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/ddb499dd56af135afdf2629375f68242307dcc9b))
* **contracts:** include verified player identity in hero ownership replies ([531a41e](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/531a41e8e4373b046d5d64426be8c987567b46d3))


### Fixed

* **reward:** reconcile inventory, loot and wallet evidence ([4301f60](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/4301f60575093ffe39f2a74ad57fc08aa299acd9))

## [12.0.0](https://github.com/ProjectLanternDI3P1P2/reward-backend/compare/contracts-v11.0.0...contracts-v12.0.0) (2026-12-24)


### Added

* **progression:** confirmer durablement le traitement des victoires ([fb51613](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/fb51613b0744c8f9bffbee3ff8958a2a5c24a9f9))
* **reward:** journaliser les mouvements d’inventaire et les bilans du lot C ([542d1be](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/542d1becc112e1e57016879a576533f1ebe0c9d2))
* **reward:** persist and confirm each accepted victory for Combat ([6800ca6](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/6800ca62797239246eaffac7198b6d5dc3c8fd34))
* **rewards:** record run inventory evidence and publish revisioned closures ([c55ee02](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/c55ee0203bcd22c7066d5b1b0612a20bd2b626bf))


### Fixed

* **reward:** preserve unknown starting party size for combat XP (lot A) ([5fee055](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/5fee055f34e41e4909a4c2bff97f5528ae96b808))
* **reward:** preserve unknown starting party size in combat XP events ([a9c24e4](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/a9c24e4dec4632e1c0d48f95a6b8f7b6d81f0a88))

## [11.0.0](https://github.com/ProjectLanternDI3P1P2/reward-backend/compare/contracts-v10.0.0...contracts-v11.0.0) (2026-12-21)


### Added

* **reward:** give each hero Life and Moonlight flasks refilled at each run ([7ef7123](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/7ef712319e6ba5cd55ccda7636bf7904a505e65f))
* **reward:** refill the flasks of a hero entering a run ([ce62c8a](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/ce62c8aa0b6361580f7529af392529c1b76ae1cd))

## [10.0.0](https://github.com/ProjectLanternDI3P1P2/reward-backend/compare/contracts-v9.0.0...contracts-v10.0.0) (2026-12-20)


### Added

* **reward:** group experience malus and shared loot ([0c8b05b](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/0c8b05b8cb95d46368975f2c362fa94caeb8e5a3))
* **reward:** lower the experience of a group run by 15 percent ([5206063](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/52060632762f06dca5bcfac2947d276a5bbb8c9e))


### Fixed

* **reward:** reconcile multiplayer with current dev contracts and tests ([14a631a](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/14a631afaeb41b0b3c869550ce8d6db7263e7832))

## [9.0.0](https://github.com/ProjectLanternDI3P1P2/reward-backend/compare/contracts-v8.0.0...contracts-v9.0.0) (2026-12-18)


### Added

* **reward:** use the current bag in each fight and let a run drink potions for good ([f184202](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/f184202a3192d10f1dff6ef087704152c7f323d5))
* **reward:** use the current bag in each fight and let a run drink potions for good ([c8be1d9](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/c8be1d92b2912a68195fee27f6fe955c66157dfa))

## [8.0.0](https://github.com/ProjectLanternDI3P1P2/reward-backend/compare/contracts-v7.0.0...contracts-v8.0.0) (2026-12-16)


### Added

* **inventory:** give items stats, create the bag on the first chest claim ([03c5469](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/03c546974380aee9119e8a99a02ded58744478c4))


### Fixed

* **chest-loot:** reserve loot for the first authenticated opener ([a4daf46](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/a4daf468fbd76edd3f922c168f3967b2dc2f758f))

## [7.0.0](https://github.com/ProjectLanternDI3P1P2/reward-backend/compare/contracts-v6.0.0...contracts-v7.0.0) (2026-12-15)


### Added

* **reward:** persist one XP roll per winning combat ([3746ea0](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/3746ea0862ccea4e3aed866e4f1d53bcc694dcb7))

## [6.0.0](https://github.com/ProjectLanternDI3P1P2/reward-backend/compare/contracts-v5.0.0...contracts-v6.0.0) (2026-12-15)


### Added

* **contracts:** describe the combat effects of consumables ([4c7cf56](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/4c7cf56b4a756519a111f0b149d9ea542f193118))
* **contracts:** expose the combat inventory snapshot of a hero for a run ([26d918f](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/26d918f32ee7f1417175d637ebe91cbf074e5b03))
* **contracts:** expose the combat inventory snapshot of a hero for a run ([aca8eb0](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/aca8eb0c856da4053c383e7f07cb9282b7a08fcb))


### Changed

* **contracts:** drop the antidote consumable effect ([8473f4a](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/8473f4ade8f02a880c8a60e9910d1d293932bdad))
* **reward:** align the combat inventory snapshot with repository conventions ([8379398](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/8379398cda39b4b1381ba2b5c11d62d7be30b5eb))

## [5.0.0](https://github.com/ProjectLanternDI3P1P2/reward-backend/compare/contracts-v4.0.0...contracts-v5.0.0) (2026-11-27)


### Added

* **chest:** prevent loot loss when inventory capacity is insufficient ([de124b2](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/de124b2d266f5c14777d297ee2e770206e0fc435))
* **contracts:** add RewardPlayerService participation contract ([682291d](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/682291d65b2aae6ce14841a83e94b1653ed8a89e))
* **reward:** expose group reward distribution of a run ([4e21eaf](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/4e21eaf9d677516a63da2b09f6bd753851430b25))

## [4.0.0](https://github.com/ProjectLanternDI3P1P2/reward-backend/compare/contracts-v3.0.0...contracts-v4.0.0) (2026-10-23)


### Added

* **reward:** grant enemy loot and guarantee a high-rarity item from bosses ([2103143](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/21031438756afd40ce705ac0d69c497b3d530856))

## [3.0.0](https://github.com/ProjectLanternDI3P1P2/reward-backend/compare/contracts-v2.0.0...contracts-v3.0.0) (2026-10-20)


### Added

* **contracts:** add active equipment grpc contract ([a9d9565](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/a9d956568a71479d4d9d06f7353ddb2af716fd24))
* **contracts:** define inventory grpc contract ([a32cb37](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/a32cb37bd5e1b7be09315459a663ac902990e2b8))
* **reward:** add inventory and marketplace domain ([83e43e2](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/83e43e2eda04da7b8309ad7cce0031530dba19e9))
* **reward:** generate chest loot by dungeon context ([ebd6a80](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/ebd6a80c3b164a5b7aea0efc7c2c734711ebe4a3))
* **reward:** generate chest loot by dungeon context ([c2ce115](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/c2ce115505509fcd856a6535ea1bc87156952863))


### Fixed

* edit configurations name ([9049a2e](https://github.com/ProjectLanternDI3P1P2/reward-backend/commit/9049a2ee5698b9003115d50ddb7dd5413e774c8f))

## [2.0.0](https://github.com/ProjectLanternDI3P1P2/dotnet-backend-template/compare/contracts-v1.0.0...contracts-v2.0.0) (2026-09-23)


### Added

* publish player created events through RabbitMQ ([40727b6](https://github.com/ProjectLanternDI3P1P2/dotnet-backend-template/commit/40727b6125a422e1cbbeefaab2d17520c4ce2650))
* publish player created events through RabbitMQ ([cccf22e](https://github.com/ProjectLanternDI3P1P2/dotnet-backend-template/commit/cccf22eebfad251aee42150c4ba83fea8879c20c))

## 1.0.0 (2026-09-22)


### ⚠ BREAKING CHANGES

* **contracts:** release protobuf contracts independently

### Added

* **contracts:** publish protobuf package ([5df7049](https://github.com/ProjectLanternDI3P1P2/dotnet-backend-template/commit/5df7049dcb876f7f821bc58759f0fef43d7e6ec6))
* **contracts:** release protobuf contracts independently ([d7cefcb](https://github.com/ProjectLanternDI3P1P2/dotnet-backend-template/commit/d7cefcb8b517075887b9f33c90c4262bac64a212))
* Mise en place d'un exemple de service GRPC client et serveur ([550c759](https://github.com/ProjectLanternDI3P1P2/dotnet-backend-template/commit/550c759e0f5de9d7d8cebb07b2f489016918cb07))

## Changelog

All notable changes to the Protocol Buffer contracts are documented in this file.

Contract releases use the form `Vn` (`n.0.0` in the NuGet package and the
`contracts-vn.0.0` Git tag). A release is created only when files under
`Reward.Contracts/` change.
