const fs = require("fs");
const path = require("path");
const hre = require("hardhat");
require("dotenv").config();

async function main() {
  const [deployer] = await hre.ethers.getSigners();
  const network = await hre.ethers.provider.getNetwork();

  console.log("Deploying IsekaiItems dengan akun:", deployer.address);
  console.log("Network:", hre.network.name, "| Chain ID:", network.chainId.toString());

  const baseURI =
    process.env.BASE_ITEM_URI ||
    "ipfs://bafybeigdyrzt5sfp7udm7hu76uh7y26nf3efuylqabf3oclgtqy55fbzdi/";

  const IsekaiItems = await hre.ethers.getContractFactory("IsekaiItems");
  const isekaiItems = await IsekaiItems.deploy(baseURI, deployer.address);
  await isekaiItems.waitForDeployment();

  const contractAddress = await isekaiItems.getAddress();
  console.log("IsekaiItems berhasil di-deploy ke alamat:", contractAddress);

  // Ekspor alamat kontrak & ABI untuk integrasi tim Frontend / DApp
  const artifact = await hre.artifacts.readArtifact("IsekaiItems");
  const exportData = {
    network: hre.network.name,
    chainId: Number(network.chainId),
    contractAddress,
    deployer: deployer.address,
    abi: artifact.abi,
  };

  const outputPath = path.join(__dirname, "..", "deployed-contract.json");
  fs.writeFileSync(outputPath, JSON.stringify(exportData, null, 2));
  console.log("Artefak integrasi disimpan ke:", outputPath);
}

main().catch((error) => {
  console.error(error);
  process.exitCode = 1;
});