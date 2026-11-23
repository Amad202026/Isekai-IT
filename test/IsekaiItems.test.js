const { expect } = require("chai");
const { ethers } = require("hardhat");

describe("IsekaiItems ERC-1155", function () {
  const BASE_URI =
    "ipfs://bafybeigdyrzt5sfp7udm7hu76uh7y26nf3efuylqabf3oclgtqy55fbzdi/";

  async function deployFixture() {
    const [owner, player1, player2] = await ethers.getSigners();
    const IsekaiItems = await ethers.getContractFactory("IsekaiItems");
    const isekaiItems = await IsekaiItems.deploy(BASE_URI, owner.address);
    await isekaiItems.waitForDeployment();
    return { isekaiItems, owner, player1, player2 };
  }

  it("Menyimpan nama, simbol, dan format URI per token dengan benar", async function () {
    const { isekaiItems } = await deployFixture();
    expect(await isekaiItems.name()).to.equal("ISEKAI-IT Game Items");
    expect(await isekaiItems.symbol()).to.equal("ISKI");
    expect(await isekaiItems.uri(1)).to.equal(`${BASE_URI}1.json`);
  });

  it("Mengizinkan owner melakukan mint tunggal dan mencatat totalSupply", async function () {
    const { isekaiItems, player1 } = await deployFixture();
    await isekaiItems.mint(player1.address, 1, 5, "0x");

    expect(await isekaiItems.balanceOf(player1.address, 1)).to.equal(5);
    expect(await isekaiItems["totalSupply(uint256)"](1)).to.equal(5);
  });

  it("Mengizinkan owner melakukan mintBatch beberapa item sekaligus", async function () {
    const { isekaiItems, player1 } = await deployFixture();
    await isekaiItems.mintBatch(player1.address, [1, 2, 3], [10, 1, 3], "0x");

    expect(await isekaiItems.balanceOf(player1.address, 1)).to.equal(10);
    expect(await isekaiItems.balanceOf(player1.address, 2)).to.equal(1);
    expect(await isekaiItems.balanceOf(player1.address, 3)).to.equal(3);
  });

  it("Menolak percobaan mint oleh akun selain owner", async function () {
    const { isekaiItems, player1, player2 } = await deployFixture();
    await expect(
      isekaiItems.connect(player1).mint(player2.address, 1, 1, "0x")
    ).to.be.revertedWithCustomError(isekaiItems, "OwnableUnauthorizedAccount");
  });
});