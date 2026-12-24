// WraithDown Update Checker

(function() {
  const GITHUB_REPO = 'the-drift-lab/Wraithdown';
  
  window.wraithdownCheckForUpdates = async function(currentVersion) {
    try {
      const response = await fetch(`https://api.github.com/repos/${GITHUB_REPO}/releases/latest`);
      if (!response.ok) return null;
      
      const data = await response.json();
      const newVersion = data.tag_name || 'unknown';
      
      // Simple version comparison (works for semver tags like v1.0.1, v1.1.0)
      if (isNewer(newVersion, currentVersion)) {
        return { 
          version: newVersion,
          url: data.html_url,
          notes: data.body || 'No release notes available'
        };
      }
      
      return null;
    } catch (e) {
      console.error('Update check failed:', e);
      return null; // Silent failure - app works offline by design
    }
  };

  function isNewer(newVer, oldVer) {
    if (!newVer || !oldVer) return false;
    
    const newParts = newVer.replace(/^v/, '').split('.').map(Number);
    const oldParts = oldVer.replace(/^v/, '').split('.').map(Number);
    
    for (let i = 0; i < Math.max(newParts.length, oldParts.length); i++) {
      if ((newParts[i] || 0) > (oldParts[i] || 0)) return true;
      if ((newParts[i] || 0) < (oldParts[i] || 0)) return false;
    }
    
    return false; // Equal versions
  }

})(); // End IIFE wrapper

// Global update checker function for use in HTML init code
window.checkForWraithdownUpdates = async function() {
  const currentVersion = localStorage.getItem('wraithdown_version_v4') || '1.0.0';
  
  try {
    const result = await window.wraithdownCheckForUpdates(currentVersion);
    
    if (result) {
      // New version found! Show update dialog
      setTimeout(() => showUpdateDialog(result), 500);
      return true;
    } else {
      // Up to date - store current version as installed
      localStorage.setItem('wraithdown_version_v4', currentVersion);
      return false;
    }
    
  } catch (e) {
    console.log('Update check failed silently:', e.message);
    return null; // Don't alert user, just log it
  }
};

function showUpdateDialog(updateInfo) {
  const message = `New version available: ${updateInfo.version}\n\n${updateInfo.notes}`;
  
  if (confirm(message + '\n\nOpen download page?')) {
    window.open(updateInfo.url, '_blank');
    
    // Update stored version after opening browser tab
    setTimeout(() => {
      localStorage.setItem('wraithdown_version_v4', updateInfo.version);
    }, 1000);
  } else {
    // User declined - mark as "seen" so we don't prompt again until next release
    localStorage.setItem('wraithdown_version_dismissed_' + Date.now(), true);
  }
}